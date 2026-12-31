using Xunit;
using ZAYNA.Infrastructure.Services;

namespace ZAYNA.Tests
{
    public class EmailRetryPolicyTests
    {
        [Fact]
        public void Retries_back_off_then_stop()
        {
            Assert.Equal(TimeSpan.FromMinutes(1), EmailRetryPolicy.NextDelay(1));
            Assert.Equal(TimeSpan.FromHours(6), EmailRetryPolicy.NextDelay(5));
            Assert.Null(EmailRetryPolicy.NextDelay(6));
        }

        [Fact]
        public void Same_email_in_the_same_window_has_the_same_key()
        {
            var now = new DateTime(2030, 1, 1, 10, 1, 0, DateTimeKind.Utc);
            var key = EmailRetryPolicy.DedupeKey("A@x.test", "s", "h", now);

            Assert.Equal(key, EmailRetryPolicy.DedupeKey("a@x.test", "s", "h", now.AddMinutes(5)));
            Assert.NotEqual(key, EmailRetryPolicy.DedupeKey("a@x.test", "s", "other", now));
            Assert.NotEqual(key, EmailRetryPolicy.DedupeKey("a@x.test", "s", "h", now.AddMinutes(20)));
        }

        [Fact]
        public async Task In_memory_retry_stops_at_the_first_success()
        {
            var calls = 0;
            var sent = await EmailRetryPolicy.SendWithRetryAsync(
                () => Task.FromResult(++calls == 2), TimeSpan.Zero, TimeSpan.Zero);

            Assert.True(sent);
            Assert.Equal(2, calls);
        }

        [Fact]
        public async Task In_memory_retry_reports_failure()
        {
            var calls = 0;
            var sent = await EmailRetryPolicy.SendWithRetryAsync(
                () => { calls++; return Task.FromResult(false); }, TimeSpan.Zero, TimeSpan.Zero);

            Assert.False(sent);
            Assert.Equal(3, calls);
        }
    }
}
