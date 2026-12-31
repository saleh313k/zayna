using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Zayna.Core.Interfaces;
using ZAYNA.Core.Entities;
using ZAYNA.Infrastructure.Data;
using ZAYNA.Infrastructure.Services;

namespace ZAYNA.Tests.Integration
{
    public class EmailOutboxTests
    {
        private sealed class FakeTransport : IEmailService
        {
            private int _calls;
            public int Calls => _calls;
            public bool Up { get; set; } = true;

            public async Task<bool> SendEmailAsync(string to, string subject, string htmlContent)
            {
                Interlocked.Increment(ref _calls);
                await Task.Delay(50);
                return Up;
            }

            public Task<bool> SendOtpEmailAsync(string to, string otpCode) => Task.FromResult(Up);
            public Task<bool> SendBookingConfirmationAsync(string to, string bookingDetails) => Task.FromResult(Up);
        }

        private static async Task QueueAsync(TestDatabase db)
        {
            var services = new ServiceCollection();
            services.AddScoped(_ => db.NewContext());
            await using var provider = services.BuildServiceProvider();
            var queue = new QueuedEmailService(
                provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<QueuedEmailService>.Instance);

            Assert.True(await queue.SendEmailAsync("customer@example.test", "Booking confirmed", "<p>details</p>"));
        }

        private static async Task ProcessAsync(TestDatabase db, FakeTransport transport, DateTime now)
        {
            await using var context = db.NewContext();
            await EmailOutboxProcessor.ProcessDueAsync(context, transport, now, NullLogger.Instance);
        }

        private static async Task<EmailOutboxMessage> SingleAsync(TestDatabase db)
        {
            await using var context = db.NewContext();
            return await context.EmailOutbox.AsNoTracking().SingleAsync();
        }

        [SqlServerFact]
        public async Task The_same_email_is_queued_and_sent_once()
        {
            await using var db = await TestDatabase.CreateAsync();
            var transport = new FakeTransport();
            await QueueAsync(db);
            await QueueAsync(db);
            var later = DateTime.UtcNow.AddSeconds(1);

            await Task.WhenAll(ProcessAsync(db, transport, later), ProcessAsync(db, transport, later));

            Assert.Equal(1, transport.Calls);
            var message = await SingleAsync(db);
            Assert.Equal(EmailOutboxStatus.Sent, message.Status);
            Assert.Equal(string.Empty, message.HtmlBody);
        }

        [SqlServerFact]
        public async Task A_mail_outage_delays_the_email_instead_of_losing_it()
        {
            await using var db = await TestDatabase.CreateAsync();
            var transport = new FakeTransport { Up = false };
            await QueueAsync(db);
            var now = DateTime.UtcNow.AddSeconds(1);

            await ProcessAsync(db, transport, now);
            await ProcessAsync(db, transport, now);          // not due yet: no second attempt
            Assert.Equal(1, transport.Calls);
            Assert.Equal(EmailOutboxStatus.Pending, (await SingleAsync(db)).Status);

            transport.Up = true;
            await ProcessAsync(db, transport, now.AddMinutes(2));

            Assert.Equal(2, transport.Calls);
            Assert.Equal(EmailOutboxStatus.Sent, (await SingleAsync(db)).Status);
        }

        [SqlServerFact]
        public async Task Delivery_is_given_up_after_the_last_retry()
        {
            await using var db = await TestDatabase.CreateAsync();
            var transport = new FakeTransport { Up = false };
            await QueueAsync(db);
            var now = DateTime.UtcNow.AddSeconds(1);

            for (var attempt = 0; attempt < 6; attempt++)
            {
                await ProcessAsync(db, transport, now);
                now = now.AddHours(7);
            }

            var message = await SingleAsync(db);
            Assert.Equal(6, message.Attempts);
            Assert.Equal(EmailOutboxStatus.Failed, message.Status);
        }
    }
}
