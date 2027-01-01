using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ZAYNA.Infrastructure.Services
{
    /// <summary>Pure rules of email delivery: when to retry and what counts as the same email.</summary>
    public static class EmailRetryPolicy
    {
        private static readonly TimeSpan[] Delays =
        {
            TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15),
            TimeSpan.FromHours(1), TimeSpan.FromHours(6)
        };

        /// <summary>Wait before the next try after <paramref name="attempts"/> failed ones; null = give up.</summary>
        public static TimeSpan? NextDelay(int attempts) =>
            attempts >= 1 && attempts <= Delays.Length ? Delays[attempts - 1] : null;

        /// <summary>Identical content to the same address within the same 10 minutes is one email.</summary>
        public static string DedupeKey(string to, string subject, string html, DateTime utcNow)
        {
            var window = (utcNow.Ticks / TimeSpan.FromMinutes(10).Ticks).ToString(CultureInfo.InvariantCulture);
            var bytes = Encoding.UTF8.GetBytes(string.Join('\n', to.Trim().ToLowerInvariant(), subject, html, window));
            return Convert.ToHexString(SHA256.HashData(bytes));
        }

        /// <summary>
        /// Short in-memory retries for emails that must not be stored (password reset and verification links).
        /// Returns false when every attempt failed. Call from a background task only.
        /// </summary>
        public static async Task<bool> SendWithRetryAsync(Func<Task<bool>> send, params TimeSpan[] waits)
        {
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    if (await send()) return true;
                }
                catch (Exception) when (attempt < waits.Length)
                {
                    // retried below; the last failure is thrown to the caller, which logs it
                }

                if (attempt >= waits.Length) return false;
                await Task.Delay(waits[attempt]);
            }
        }
    }
}
