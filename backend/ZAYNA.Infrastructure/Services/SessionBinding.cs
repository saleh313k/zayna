using System.Security.Cryptography;
using System.Text;

namespace ZAYNA.Infrastructure.Services
{
    /// <summary>
    /// Ties every login token to the user's CURRENT password hash, so that changing the password ends all older sessions
    /// (the token carries a short fingerprint; the API compares it with the database on every request).
    /// A password reset, a password change, or Google claiming an unverified email account all change the hash, and therefore
    /// sign out whoever held an older token (for example a thief who stole a session). Accounts without a password
    /// (Google) have a constant fingerprint, so their sessions only end by expiry or when the account is disabled.
    /// The fingerprint is a truncated one-way hash of the (already salted, slow) password hash: it reveals nothing useful.
    /// </summary>
    public static class SessionBinding
    {
        public const string ClaimType = "pv";

        public static string Fingerprint(string? passwordHash)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes("zayna-session-v1|" + (passwordHash ?? string.Empty)));
            return Convert.ToHexString(bytes, 0, 8).ToLowerInvariant();   // 64 bits is plenty for this purpose
        }

        /// <summary>
        /// True only when the token has a fingerprint and it matches the current hash. Tokens issued before this feature
        /// have no fingerprint and are rejected: their holders sign in once more.
        /// </summary>
        public static bool Matches(string? tokenFingerprint, string? currentPasswordHash) =>
            !string.IsNullOrEmpty(tokenFingerprint) &&
            CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(tokenFingerprint),
                Encoding.ASCII.GetBytes(Fingerprint(currentPasswordHash)));
    }
}
