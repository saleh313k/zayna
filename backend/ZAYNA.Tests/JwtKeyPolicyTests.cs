using System.Text.Json;
using Xunit;
using ZAYNA.Infrastructure.Services;

namespace ZAYNA.Tests
{
    public class JwtKeyPolicyTests
    {
        private const string Good = "k9Qv2mZp7Xr4Lt8Bn1Wc6Ys3Df5Gh0JaUeI";

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("too-short")]
        [InlineData("YOUR_SECRET_KEY_GOES_HERE_1234567890")]
        [InlineData("please-CHANGE_THIS-before-deploying-123456")]
        [InlineData("replace-with-48-random-bytes-in-base64-do-not-reuse-the-dev-key")]
        [InlineData("YourSuperSecretKeyForJwtTokenGenerationMinimum32Characters!")]
        public void Rejects_missing_short_or_placeholder_keys(string? key)
            => Assert.NotNull(JwtKeyPolicy.Validate(key, isDevelopment: true));

        [Fact]
        public void Development_key_is_accepted_only_in_development()
        {
            const string key = "DEV-ONLY-0123456789012345678901234567890";
            Assert.Null(JwtKeyPolicy.Validate(key, isDevelopment: true));
            Assert.NotNull(JwtKeyPolicy.Validate(key, isDevelopment: false));
        }

        [Fact]
        public void Accepts_a_private_random_key()
            => Assert.Null(JwtKeyPolicy.Validate(Good, isDevelopment: false));
    }
}
