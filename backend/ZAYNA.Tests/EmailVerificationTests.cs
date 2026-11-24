using Microsoft.Extensions.Configuration;
using Xunit;
using ZAYNA.Infrastructure.Services;

namespace ZAYNA.Tests;

public class EmailVerificationTokenTests
{
    private static readonly byte[] Key = EmailVerificationTokens.DeriveKey("unit-test-secret-key-that-is-long-enough-123456");
    private static readonly Guid UserId = Guid.Parse("a1b2c3d4-e5f6-4789-abcd-ef0123456789");
    private const string Email = "aisha@customer.example";
    private static readonly DateTime Now = new(2030, 6, 1, 12, 0, 0, DateTimeKind.Utc);

    private static string NewToken(DateTime? expires = null, string email = Email) =>
        EmailVerificationTokens.Create(Key, UserId, expires ?? Now.AddHours(48), email);

    [Fact]
    public void A_fresh_token_is_valid_and_exposes_the_user_id()
    {
        var token = NewToken();
        Assert.True(EmailVerificationTokens.TryReadUserId(token, out var id));
        Assert.Equal(UserId, id);
        Assert.True(EmailVerificationTokens.IsValid(Key, token, Email, Now));
    }

    [Fact]
    public void An_expired_token_is_rejected()
    {
        var token = NewToken(Now.AddHours(48));
        Assert.True(EmailVerificationTokens.IsValid(Key, token, Email, Now.AddHours(47)));
        Assert.False(EmailVerificationTokens.IsValid(Key, token, Email, Now.AddHours(49)));
    }

    [Fact]
    public void A_token_only_proves_the_address_it_was_issued_for()
    {
        Assert.False(EmailVerificationTokens.IsValid(Key, NewToken(), "someone.else@example.com", Now));
    }

    [Fact]
    public void The_address_comparison_ignores_case_and_surrounding_spaces()
    {
        Assert.True(EmailVerificationTokens.IsValid(Key, NewToken(), "  Aisha@Customer.Example ", Now));
    }

    [Fact]
    public void A_token_signed_with_another_key_is_rejected()
    {
        var other = EmailVerificationTokens.DeriveKey("a-completely-different-server-secret-0987654321");
        Assert.False(EmailVerificationTokens.IsValid(Key, EmailVerificationTokens.Create(other, UserId, Now.AddHours(1), Email), Email, Now));
    }

    [Fact]
    public void Tampering_with_the_user_id_or_expiry_is_rejected()
    {
        var parts = NewToken().Split('.');
        Assert.False(EmailVerificationTokens.IsValid(Key, Guid.NewGuid().ToString("N") + "." + parts[1] + "." + parts[2], Email, Now));
        Assert.False(EmailVerificationTokens.IsValid(Key, parts[0] + "." + (long.Parse(parts[1]) + 100000) + "." + parts[2], Email, Now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("garbage")]
    [InlineData("a.b")]
    [InlineData("a.b.c.d")]
    [InlineData("..")]
    [InlineData("not-a-guid.123.sig")]
    public void Malformed_tokens_are_rejected_without_throwing(string? token)
    {
        Assert.False(EmailVerificationTokens.TryReadUserId(token, out _));
        Assert.False(EmailVerificationTokens.IsValid(Key, token, Email, Now));
    }

    [Fact]
    public void An_empty_address_never_validates()
    {
        Assert.False(EmailVerificationTokens.IsValid(Key, NewToken(), "", Now));
    }

    [Fact]
    public void Password_reset_tokens_and_verification_tokens_cannot_be_swapped()
    {
        // Same secret, same user, same "binding" text: the purpose-specific key derivation must still keep them apart.
        const string secret = "unit-test-secret-key-that-is-long-enough-123456";
        var resetKey = PasswordResetTokens.DeriveKey(secret);
        var resetToken = PasswordResetTokens.Create(resetKey, UserId, Now.AddHours(1), Email);
        var verifyToken = EmailVerificationTokens.Create(EmailVerificationTokens.DeriveKey(secret), UserId, Now.AddHours(1), Email);

        Assert.False(EmailVerificationTokens.IsValid(EmailVerificationTokens.DeriveKey(secret), resetToken, Email, Now));
        Assert.False(PasswordResetTokens.IsValid(resetKey, verifyToken, Email, Now));
    }
}

public class PublicUrlTests
{
    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(v => v.Key, v => v.Value)).Build();

    [Fact]
    public void App_PublicUrl_wins_and_keeps_only_scheme_host_and_port()
    {
        var url = PublicUrl.Resolve(Config(("App:PublicUrl", "https://zayna.example:8443/some/path/"), ("Cors:AllowedOrigins", "http://other.example")));
        Assert.Equal("https://zayna.example:8443", url);
    }

    [Fact]
    public void Falls_back_to_the_first_cors_origin()
    {
        Assert.Equal("https://app.zayna.example", PublicUrl.Resolve(Config(("Cors:AllowedOrigins", " https://app.zayna.example , https://www.zayna.example "))));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("zayna.example")]
    [InlineData("ftp://zayna.example")]
    [InlineData("javascript:alert(1)")]
    public void Unusable_values_give_null(string? configured)
    {
        Assert.Null(PublicUrl.Resolve(Config(("App:PublicUrl", configured))));
    }
}

public class VerifyEmailTemplateTests
{
    [Fact]
    public void The_verification_email_contains_the_link_and_validity_in_both_languages()
    {
        const string link = "https://zayna.example/verify-email#token=abc.123.sig";
        var email = EmailTemplates.VerifyEmail("Aisha", link, 48);

        Assert.Contains(link, email.Html);
        Assert.Contains("48 hours", email.Html);
        Assert.Contains("48 ساعة", email.Html);
        Assert.Contains("dir=\"rtl\"", email.Html);
        Assert.DoesNotContain('\n', email.Subject);
    }

    [Fact]
    public void The_users_name_is_html_encoded()
    {
        var email = EmailTemplates.VerifyEmail("<script>x</script>", "https://zayna.example/verify-email#token=a.1.b", 48);
        Assert.DoesNotContain("<script>", email.Html);
    }
}
