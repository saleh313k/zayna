using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Zayna.Core.Interfaces;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.Infrastructure.Services
{
    /// <summary>
    /// "Sending" here only stores the email; <see cref="EmailOutboxWorker"/> delivers it. So a request never waits for the
    /// mail server, and nothing is lost while it is down. Used for booking emails.
    /// </summary>
    public class QueuedEmailService : IEmailService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<QueuedEmailService> _logger;

        public QueuedEmailService(IServiceScopeFactory scopeFactory, ILogger<QueuedEmailService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        public async Task<bool> SendEmailAsync(string to, string subject, string htmlContent)
        {
            if (string.IsNullOrWhiteSpace(to) || to.Length > 256) return false;

            var now = DateTime.UtcNow;
            subject = subject.Length > 500 ? subject[..500] : subject;

            // Own scope: a failed insert must not stay tracked in the request's DbContext.
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.EmailOutbox.Add(new EmailOutboxMessage
            {
                ToEmail = to,
                Subject = subject,
                HtmlBody = htmlContent,
                DedupeKey = EmailRetryPolicy.DedupeKey(to, subject, htmlContent, now),
                Status = EmailOutboxStatus.Pending,
                CreatedAt = now,
                NextAttemptAt = now
            });

            try
            {
                await context.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                _logger.LogInformation("Duplicate email not queued again.");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not queue an email.");
                return false;
            }
        }

        public Task<bool> SendOtpEmailAsync(string to, string otpCode)
        {
            var content = EmailTemplates.Otp(otpCode);
            return SendEmailAsync(to, content.Subject, content.Html);
        }

        public Task<bool> SendBookingConfirmationAsync(string to, string bookingDetails)
        {
            var content = EmailTemplates.PlainDetails(bookingDetails);
            return SendEmailAsync(to, content.Subject, content.Html);
        }
    }
}
