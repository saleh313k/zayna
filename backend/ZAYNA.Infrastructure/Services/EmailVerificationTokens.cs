using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ZAYNA.Infrastructure.Services
{
    /// <summary>
    /// Stateless, signed "verify my email" tokens (no database table). Token = {userId}.{expiryUnixSeconds}.{HMAC-SHA256}.
    /// The signature covers the EMAIL ADDRESS being verified, so a token only ever proves that one address, and the key is
    /// derived with a different purpose label than the password-reset key, so tokens of the two kinds are not interchangeable.
    /// Verifying twice is harmless (the flag is simply already true), so tokens need not be single-use.
    /// </summary>
    public static class EmailVerificationTokens
    {
        private const int MaxTokenLength = 256;

        public static byte[] DeriveKey(string secret) =>
            SHA256.HashData(Encoding.UTF8.GetBytes("zayna-email-verify-v1|" + secret));

        public static string Create(byte[] key, Guid userId, DateTime expiresUtc, string email)
        {
            var payload = userId.ToString("N") + "." + ToUnixSeconds(expiresUtc).ToString(CultureInfo.InvariantCulture);
            return payload + "." + Sign(key, payload, email);
        }

        /// <summary>Reads the (unverified!) user id so the caller can load the user's email and then call <see cref="IsValid"/>.</summary>
        public static bool TryReadUserId(string? token, out Guid userId)
        {
            userId = Guid.Empty;
            var parts = Split(token);
            return parts != null && Guid.TryParseExact(parts[0], "N", out userId);
        }

        public static bool IsValid(byte[] key, string? token, string email, DateTime nowUtc)
        {
            var parts = Split(token);
            if (parts == null || string.IsNullOrWhiteSpace(email)) return false;
            if (!long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var expiry)) return false;
            if (ToUnixSeconds(nowUtc) > expiry) return false;

            var expected = Sign(key, parts[0] + "." + parts[1], email);
            return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(parts[2]));
        }

        private static string[]? Split(string? token)
        {
            if (string.IsNullOrWhiteSpace(token) || token.Length > MaxTokenLength) return null;
            var parts = token.Trim().Split('.');
            return parts.Length == 3 && parts.All(p => p.Length > 0) ? parts : null;
        }

        private static string Sign(byte[] key, string payload, string email)
        {
            using var hmac = new HMACSHA256(key);
            var mac = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload + "|" + email.Trim().ToLowerInvariant()));
            return Convert.ToBase64String(mac).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static long ToUnixSeconds(DateTime utc) =>
            new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeSeconds();
    }
}
