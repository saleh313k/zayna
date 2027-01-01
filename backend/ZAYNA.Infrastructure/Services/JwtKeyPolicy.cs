using System.Security.Cryptography;
using System.Text;

namespace ZAYNA.Infrastructure.Services
{
    /// <summary>
    /// Rejects JWT signing keys that must never be used. Keys that were committed to this public repository are
    /// remembered only as SHA-256 fingerprints.
    /// </summary>
    public static class JwtKeyPolicy
    {
        private static readonly HashSet<string> BurnedFingerprints = new(StringComparer.Ordinal)
        {
            "98fec27b22d041ffa63b16e941d98e74a7904d5919e0750ec5dad52981ac47a2",
            "cb9fa51e97fd44311f2a599f7bd4518e968f816ae1b4edb2fb75d1b42f4dcd7b",
        };

        /// <summary>Why the key is unacceptable, or null when it may be used.</summary>
        public static string? Validate(string? secret, bool isDevelopment)
        {
            if (string.IsNullOrWhiteSpace(secret) || secret.Length < 32 ||
                secret.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase) ||
                secret.StartsWith("replace-with", StringComparison.OrdinalIgnoreCase) || // .env.production.example
                secret.StartsWith("YourSuperSecret", StringComparison.OrdinalIgnoreCase) ||          // setup.sh / setup.ps1
                secret.Contains("CHANGE_THIS", StringComparison.OrdinalIgnoreCase))
                return "JwtSettings:SecretKey must be set to a private, random secret of at least 32 characters.";

            var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret))).ToLowerInvariant();
            if (BurnedFingerprints.Contains(fingerprint))
                return "JwtSettings:SecretKey is a publicly known key (it was committed to the repository). Generate a new random secret.";

            if (!isDevelopment && secret.StartsWith("DEV-ONLY", StringComparison.OrdinalIgnoreCase))
                return "JwtSettings:SecretKey is the development-only key. Set a private secret (e.g. JWT_SECRET_KEY) outside Development.";

            return null;
        }
    }
}
