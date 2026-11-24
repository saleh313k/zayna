using Xunit;
using ZAYNA.Infrastructure.Services;

namespace ZAYNA.Tests;

public class SessionBindingTests
{
    private const string HashA = "$2a$12$abcdefghijklmnopqrstuuABCDEFGHIJKLMNOPQRSTUVWXYZ0123456";
    private const string HashB = "$2a$12$a-different-hash-after-the-password-was-changed-0123456789";

    [Fact]
    public void A_token_matches_the_password_it_was_issued_for()
    {
        Assert.True(SessionBinding.Matches(SessionBinding.Fingerprint(HashA), HashA));
    }

    [Fact]
    public void Changing_the_password_ends_the_old_session()
    {
        var oldSession = SessionBinding.Fingerprint(HashA);
        Assert.False(SessionBinding.Matches(oldSession, HashB));
        Assert.True(SessionBinding.Matches(SessionBinding.Fingerprint(HashB), HashB));   // the fresh token works
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Tokens_without_a_fingerprint_are_rejected(string? claim)
    {
        Assert.False(SessionBinding.Matches(claim, HashA));
        Assert.False(SessionBinding.Matches(claim, null));
    }

    [Fact]
    public void A_made_up_or_truncated_fingerprint_is_rejected()
    {
        Assert.False(SessionBinding.Matches("0000000000000000", HashA));
        Assert.False(SessionBinding.Matches(SessionBinding.Fingerprint(HashA)[..8], HashA));
    }

    [Fact]
    public void Accounts_without_a_password_keep_a_stable_fingerprint()
    {
        // Google-only accounts: the hash is null/empty, so their session is not ended by this check.
        Assert.Equal(SessionBinding.Fingerprint(null), SessionBinding.Fingerprint(string.Empty));
        Assert.True(SessionBinding.Matches(SessionBinding.Fingerprint(null), null));
    }

    [Fact]
    public void The_fingerprint_is_short_hex_and_does_not_expose_the_hash()
    {
        var fingerprint = SessionBinding.Fingerprint(HashA);
        Assert.Matches("^[0-9a-f]{16}$", fingerprint);
        Assert.DoesNotContain("abcdefghijkl", fingerprint);
        Assert.Equal(fingerprint, SessionBinding.Fingerprint(HashA));   // deterministic
    }

    [Fact]
    public void A_google_account_that_gains_a_password_ends_its_old_sessions()
    {
        var googleSession = SessionBinding.Fingerprint(null);
        Assert.False(SessionBinding.Matches(googleSession, HashA));
    }
}
