using Microsoft.Extensions.Configuration;
using Zayna.Core.Exceptions;
using ZAYNA.Core.WhatsApp;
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
public class WhatsAppSafetyAndClientTests
{
    [Fact]
    public void Redacts_contacts_but_keeps_dates_and_times()
    {
        Assert.Equal("[email] [number] 2026-12-31 10:00", Redactor.Clean("a.b@x.om +968 9123 4567 2026-12-31 10:00"));
        Assert.Equal("رقمي [number]", Redactor.Clean("رقمي ٩١٢٣٤٥٦٧"));
    }

    [Theory]
    [InlineData("I have booked it", false)]
    [InlineData("Your appointment has been cancelled.", false)]
    [InlineData("تم الحجز بنجاح", false)]
    [InlineData("Free at 15:45", false)]
    [InlineData("Free at 10:00 or ١١:٠٠", true)]
    [InlineData("Which day would you like to book?", true)]
    public void Guard_blocks_claims_and_unknown_times(string reply, bool safe) =>
        Assert.Equal(safe, ReplyGuard.IsSafe(reply, new[] { "{\"times\":[\"10:00\",\"11:00\"]}" }, false));

    private sealed class Stub : HttpMessageHandler, IHttpClientFactory
    {
        public readonly Queue<(int Status, string Body)> Replies = new();
        public readonly List<string> Requests = new();
        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request.Content == null ? "" : await request.Content.ReadAsStringAsync(ct));
            var (status, body) = Replies.Dequeue();
            return new HttpResponseMessage((System.Net.HttpStatusCode)status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static IConfiguration Config(params (string, string)[] values) => new ConfigurationBuilder()
        .AddInMemoryCollection(values.ToDictionary(v => v.Item1, v => (string?)v.Item2)).Build();

    private const string Accepted = "{\"messages\":[{\"id\":\"wamid.ok\"}]}";
    private static string MetaError(int code) => "{\"error\":{\"message\":\"x\",\"code\":" + code + "}}";

    [Fact]
    public async Task Send_retries_rate_limits_and_addresses_a_bsuid_as_recipient()
    {
        var stub = new Stub();
        stub.Replies.Enqueue((400, MetaError(130429)));
        stub.Replies.Enqueue((200, Accepted));
        var api = new CloudApi(stub, Config()) { RetryDelay = TimeSpan.Zero };
        Assert.Equal("wamid.ok", await api.SendAsync("111", "t", null, "OM.abc", "hi", null, default));
        Assert.Equal(2, stub.Requests.Count);
        Assert.Contains("\"recipient\":\"OM.abc\"", stub.Requests[1]);
        Assert.DoesNotContain("\"to\"", stub.Requests[1]);
    }

    [Theory]
    [InlineData(190, "META_TOKEN_INVALID")]
    [InlineData(100, "META_API_ERROR")]
    public async Task Meta_errors_are_classified_and_not_retried(int code, string expected)
    {
        var stub = new Stub();
        stub.Replies.Enqueue((400, MetaError(code)));
        var api = new CloudApi(stub, Config()) { RetryDelay = TimeSpan.Zero };
        var error = await Assert.ThrowsAsync<AppException>(() => api.SendAsync("111", "t", "96890000000", "k", "hi", null, default));
        Assert.Equal(expected, error.Code);
        Assert.Single(stub.Requests);
    }

    [Fact]
    public async Task Both_ai_adapters_read_tool_calls_and_retry_once()
    {
        var config = Config(("Ai:ApiKey", "k"), ("Ai:Model", "m"));
        var tools = new[] { new AiToolSpec("GetStaffList", "d", "{\"type\":\"object\",\"properties\":{}}") };
        var turns = new[] { new AiTurn("user", "مرحبا") };

        var stub = new Stub();
        stub.Replies.Enqueue((529, "{}"));
        stub.Replies.Enqueue((200, "{\"content\":[{\"type\":\"tool_use\",\"id\":\"1\",\"name\":\"GetStaffList\",\"input\":{}}]}"));
        var anthropic = new AnthropicAiClient(stub, config) { RetryDelay = TimeSpan.Zero };
        Assert.Equal("GetStaffList", Assert.Single((await anthropic.CompleteAsync("s", turns, tools, default)).ToolCalls).Name);
        Assert.Contains("\"input_schema\"", stub.Requests[1]);

        stub.Replies.Enqueue((200, "{\"choices\":[{\"message\":{\"content\":null,\"tool_calls\":[{\"id\":\"1\",\"function\":{\"name\":\"GetStaffList\",\"arguments\":\"{}\"}}]}}]}"));
        var openai = new OpenAiCompatibleClient(stub, config);
        Assert.Equal("GetStaffList", Assert.Single((await openai.CompleteAsync("s", turns, tools, default)).ToolCalls).Name);
    }

    [Fact]
    public void Guard_stops_the_model_quoting_its_rules()
    {
        const string rules = "Only state services, prices, staff, hours, availability and bookings that a tool returned.";
        Assert.True(ReplyGuard.LeaksPrompt("My rules: Only state services, prices, staff, hours, availability and more", rules));
        Assert.False(ReplyGuard.LeaksPrompt("Here are our services and prices.", rules));
    }

    [Fact]
    public void Half_configured_server_is_reported_without_echoing_values()
    {
        Assert.Empty(WhatsAppConfig.Problems(Config()));
        var problems = WhatsAppConfig.Problems(Config(("WhatsApp:AppId", "1"), ("WhatsApp:TokenEncryptionKey", "not-a-key")));
        Assert.Contains(problems, p => p.Contains("AppSecret"));
        Assert.Contains(problems, p => p.Contains("32 random bytes"));
        Assert.DoesNotContain(problems, p => p.Contains("not-a-key"));
    }
}
