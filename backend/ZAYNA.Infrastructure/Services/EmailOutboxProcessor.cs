using Zayna.Core.Interfaces;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.Infrastructure.Services
{
    /// <summary>
    /// Delivers due outbox emails through the real provider. Delivery is at least once: a crash between sending and
    /// recording it means that one email is sent again after the lease ends.
    /// </summary>
    public static class EmailOutboxProcessor
    {
        private const int BatchSize = 20;
        private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan Retention = TimeSpan.FromDays(7);

        public static async Task ProcessDueAsync(
            ApplicationDbContext context, IEmailService transport, DateTime utcNow, ILogger logger, CancellationToken ct = default)
        {
            var due = await context.EmailOutbox.AsNoTracking()
                .Where(m => m.Status == EmailOutboxStatus.Pending && m.NextAttemptAt <= utcNow)
                .OrderBy(m => m.NextAttemptAt)
                .Select(m => m.Id)
                .Take(BatchSize)
                .ToListAsync(ct);

            foreach (var id in due)
            {
                if (ct.IsCancellationRequested) return;

                // Claim it with one conditional UPDATE: whoever changes the row sends the email, nobody else.
                var leasedUntil = utcNow + Lease;
                var claimed = await context.EmailOutbox
                    .Where(m => m.Id == id && m.Status == EmailOutboxStatus.Pending && m.NextAttemptAt <= utcNow)
                    .ExecuteUpdateAsync(u => u
                        .SetProperty(m => m.NextAttemptAt, leasedUntil)
                        .SetProperty(m => m.Attempts, m => m.Attempts + 1), ct);
                if (claimed == 0) continue;

                var message = await context.EmailOutbox.AsNoTracking().FirstAsync(m => m.Id == id, ct);

                var sent = false;
                try
                {
                    sent = await transport.SendEmailAsync(message.ToEmail, message.Subject, message.HtmlBody);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Email {EmailId} attempt {Attempt} threw.", id, message.Attempts);
                }

                var row = context.EmailOutbox.Where(m => m.Id == id);
                if (sent)
                {
                    await row.ExecuteUpdateAsync(u => u
                        .SetProperty(m => m.Status, EmailOutboxStatus.Sent)
                        .SetProperty(m => m.SentAt, (DateTime?)utcNow)
                        .SetProperty(m => m.HtmlBody, string.Empty), ct);
                }
                else if (EmailRetryPolicy.NextDelay(message.Attempts) is { } delay)
                {
                    logger.LogWarning("Email {EmailId} attempt {Attempt} failed; retrying in {Delay}.", id, message.Attempts, delay);
                    var next = utcNow + delay;
                    await row.ExecuteUpdateAsync(u => u.SetProperty(m => m.NextAttemptAt, next), ct);
                }
                else
                {
                    logger.LogError("Email {EmailId} given up after {Attempt} attempts.", id, message.Attempts);
                    await row.ExecuteUpdateAsync(u => u.SetProperty(m => m.Status, EmailOutboxStatus.Failed), ct);
                }
            }

            var cutoff = utcNow - Retention;
            await context.EmailOutbox
                .Where(m => m.Status != EmailOutboxStatus.Pending && m.CreatedAt < cutoff)
                .ExecuteDeleteAsync(ct);
        }
    }
}
