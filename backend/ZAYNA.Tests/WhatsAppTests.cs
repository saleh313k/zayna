using System.Security.Cryptography;
using System.Text;
using Xunit;
using ZAYNA.Infrastructure.WhatsApp;

namespace ZAYNA.Tests;

public class WhatsAppTests
{
    private static byte[] Utf8(string s) => Encoding.UTF8.GetBytes(s);

    [Fact]
    public void Signature_accepts_only_the_exact_body_and_secret()
    {
        var body = Utf8("{\"a\":1}");
        var header = "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Utf8("secret"), body)).ToLowerInvariant();
        Assert.True(WebhookSignature.IsValid(body, header, "secret"));
        Assert.False(WebhookSignature.IsValid(Utf8("{\"a\":2}"), header, "secret"));
        Assert.False(WebhookSignature.IsValid(body, header, "other"));
        Assert.False(WebhookSignature.IsValid(body, null, "secret"));
        Assert.False(WebhookSignature.IsValid(body, header, ""));
    }

    [Fact]
    public void Token_is_bound_to_its_salon()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var salon = Guid.NewGuid();
        var cipher = TokenCipher.Encrypt("EAAB-token", key, salon);
        Assert.DoesNotContain("EAAB", cipher);
        Assert.Equal("EAAB-token", TokenCipher.Decrypt(cipher, key, salon));
        Assert.ThrowsAny<CryptographicException>(() => TokenCipher.Decrypt(cipher, key, Guid.NewGuid()));
    }

    [Fact]
    public void Signup_state_expires_and_cannot_move_between_salons()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var salon = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var state = SignupState.Create(salon, now, key);
        Assert.True(SignupState.IsValid(state, salon, now, key));
        Assert.False(SignupState.IsValid(state, Guid.NewGuid(), now, key));
        Assert.False(SignupState.IsValid(state, salon, now.AddMinutes(16), key));
        Assert.False(SignupState.IsValid(state + "0", salon, now, key));
    }

    private static byte[] Payload(string contact, string message) => Utf8(
        "{\"object\":\"whatsapp_business_account\",\"entry\":[{\"changes\":[{\"field\":\"messages\",\"value\":{" +
        "\"metadata\":{\"phone_number_id\":\"111\"},\"contacts\":[" + contact + "],\"messages\":[" + message + "]}}]}]}");

    [Fact]
    public void Parser_handles_a_user_with_no_phone_number()
    {
        var (messages, _) = WebhookParser.Parse(Payload(
            "{\"profile\":{\"name\":\"Sara\"},\"user_id\":\"OM.123abc\"}",
            "{\"id\":\"wamid.1\",\"from_user_id\":\"OM.123abc\",\"type\":\"text\",\"timestamp\":\"1\",\"text\":{\"body\":\"مرحبا\"}}"));
        var m = Assert.Single(messages);
        Assert.Equal("OM.123abc", m.ContactKey);
        Assert.Null(m.Phone);
        Assert.Equal("Sara", m.ContactName);
        Assert.Equal("مرحبا", m.Text);
    }

    [Fact]
    public void Parser_prefers_the_business_scoped_id_and_reads_buttons()
    {
        var (messages, _) = WebhookParser.Parse(Payload(
            "{\"wa_id\":\"96890000000\",\"user_id\":\"OM.9\"}",
            "{\"id\":\"wamid.2\",\"from\":\"96890000000\",\"type\":\"interactive\",\"interactive\":{\"button_reply\":{\"id\":\"confirm:x\",\"title\":\"Confirm\"}}}"));
        var m = Assert.Single(messages);
        Assert.Equal("OM.9", m.ContactKey);
        Assert.Equal("96890000000", m.Phone);
        Assert.Equal("confirm:x", m.ReplyId);
    }

    [Theory]
    [InlineData("yes", ConfirmationIntent.Yes)]
    [InlineData(" Yes, confirm! ", ConfirmationIntent.Yes)]
    [InlineData("نَعَمْ", ConfirmationIntent.Yes)]
    [InlineData("أكد", ConfirmationIntent.Yes)]
    [InlineData("لا", ConfirmationIntent.No)]
    [InlineData("yes but at 5", ConfirmationIntent.None)]
    [InlineData("is it ok to come late?", ConfirmationIntent.None)]
    public void Only_a_plain_answer_confirms(string text, ConfirmationIntent expected) =>
        Assert.Equal(expected, Confirmation.Read(text, null, "p1"));

    [Fact]
    public void An_old_confirm_button_does_not_confirm_a_newer_request()
    {
        Assert.Equal(ConfirmationIntent.Stale, Confirmation.Read("Confirm", "confirm:old", "new"));
        Assert.Equal(ConfirmationIntent.Yes, Confirmation.Read("Confirm", "confirm:new", "new"));
    }
}
