using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Zayna.Core.Exceptions;
using ZAYNA.Core.WhatsApp;

namespace ZAYNA.Infrastructure.WhatsApp;

public class CloudApi : IWhatsAppApi
{
    private readonly IHttpClientFactory _http;
    private readonly IConfiguration _config;
    public CloudApi(IHttpClientFactory http, IConfiguration config) { _http = http; _config = config; }

    private string Base => $"https://graph.facebook.com/{(_config["WhatsApp:GraphVersion"] is { Length: > 0 } v ? v : "v27.0")}";

    public async Task<string> ExchangeCodeAsync(string code, CancellationToken ct)
    {
        var url = $"{Base}/oauth/access_token?client_id={Uri.EscapeDataString(_config["WhatsApp:AppId"] ?? "")}" +
                  $"&client_secret={Uri.EscapeDataString(_config["WhatsApp:AppSecret"] ?? "")}&code={Uri.EscapeDataString(code)}";
        var json = await CallAsync(HttpMethod.Get, url, null, null, ct);
        return json.GetProperty("access_token").GetString()!;
    }

    public async Task<IReadOnlyList<WhatsAppPhone>> GetPhoneNumbersAsync(string wabaId, string token, CancellationToken ct)
    {
        var json = await CallAsync(HttpMethod.Get, $"{Base}/{Id(wabaId)}/phone_numbers?fields=id,display_phone_number,verified_name&limit=100", token, null, ct);
        return json.GetProperty("data").EnumerateArray().Select(p => new WhatsAppPhone(
            p.GetProperty("id").GetString()!,
            p.TryGetProperty("display_phone_number", out var d) ? d.GetString() : null,
            p.TryGetProperty("verified_name", out var v) ? v.GetString() : null)).ToList();
    }

    public Task SubscribeAsync(string wabaId, string token, CancellationToken ct) =>
        CallAsync(HttpMethod.Post, $"{Base}/{Id(wabaId)}/subscribed_apps", token, null, ct);

    public Task UnsubscribeAsync(string wabaId, string token, CancellationToken ct) =>
        CallAsync(HttpMethod.Delete, $"{Base}/{Id(wabaId)}/subscribed_apps", token, null, ct);

    public Task RegisterAsync(string phoneNumberId, string pin, string token, CancellationToken ct) =>
        CallAsync(HttpMethod.Post, $"{Base}/{Id(phoneNumberId)}/register", token, new { messaging_product = "whatsapp", pin }, ct);

    public async Task<string> SendAsync(string phoneNumberId, string token, string? phone, string contactKey, string text,
        IReadOnlyList<ReplyButton>? buttons, CancellationToken ct)
    {
        var body = new Dictionary<string, object> { ["messaging_product"] = "whatsapp", ["recipient_type"] = "individual" };
        // Phone numbers go in "to"; business-scoped user ids go in "recipient".
        if (phone != null) body["to"] = phone;
        else if (contactKey.All(char.IsAsciiDigit)) body["to"] = contactKey;
        else body["recipient"] = contactKey;

        if (buttons is { Count: > 0 })
        {
            body["type"] = "interactive";
            body["interactive"] = new
            {
                type = "button",
                body = new { text = text.Length > 1024 ? text[..1024] : text },
                action = new { buttons = buttons.Select(b => new { type = "reply", reply = new { id = b.Id, title = b.Title } }).ToArray() }
            };
        }
        else
        {
            body["type"] = "text";
            body["text"] = new { body = text.Length > 4096 ? text[..4096] : text };
        }

        var json = await CallAsync(HttpMethod.Post, $"{Base}/{Id(phoneNumberId)}/messages", token, body, ct);
        return json.GetProperty("messages")[0].GetProperty("id").GetString()!;
    }

    /// <summary>Ids come from the browser or Meta; only digits may reach a URL path.</summary>
    private static string Id(string id) => id.Length is > 0 and <= 40 && id.All(char.IsAsciiDigit)
        ? id : throw new AppException("INVALID_WHATSAPP_ID", "Invalid WhatsApp identifier.");

    private async Task<JsonElement> CallAsync(HttpMethod method, string url, string? token, object? body, CancellationToken ct)
    {
        // A client without the default factory logging: request URLs can carry the app secret and code.
        for (var attempt = 0; ; attempt++)
        {
            try { return await SendOnceAsync(method, url, token, body, ct); }
            // Only rate limits are retried: Meta refused the request, so repeating it cannot duplicate a message.
            catch (AppException ex) when (ex.Code == "META_RATE_LIMITED" && attempt < 2)
            {
                await Task.Delay(RetryDelay * (attempt * 3 + 1), ct);
            }
        }
    }

    /// <summary>Base back-off (1s, then 4s).</summary>
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(1);

    private async Task<JsonElement> SendOnceAsync(HttpMethod method, string url, string? token, object? body, CancellationToken ct)
    {
        using var client = _http.CreateClient("whatsapp");
        using var request = new HttpRequestMessage(method, url);
        if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null) request.Content = JsonContent.Create(body);
        HttpResponseMessage response;
        string content;
        try
        {
            response = await client.SendAsync(request, ct);
            content = await response.Content.ReadAsStringAsync(ct);
        }
        // Outcome unknown (the request may have arrived): never retried. The inner error is dropped on purpose.
        catch (Exception e) when (e is HttpRequestException || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new AppException("META_UNREACHABLE", "Could not reach WhatsApp.", 502);
        }
        using var owned = response;
        if (!response.IsSuccessStatusCode)
        {
            var message = "Meta rejected the request.";
            var code = 0;
            try
            {
                var error = JsonDocument.Parse(content).RootElement.GetProperty("error");
                if (error.TryGetProperty("code", out var c)) c.TryGetInt32(out code);
                message = error.GetProperty("message").GetString() ?? message;
            }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { }
            if (code == 190)
                throw new AppException("META_TOKEN_INVALID", "The WhatsApp connection expired or was revoked. Reconnect it.", 409);
            if (code is 4 or 80007 or 130429 or 131056)
                throw new AppException("META_RATE_LIMITED", "WhatsApp is limiting messages right now. Try again shortly.", 429);
            throw new AppException("META_API_ERROR", message, 502);
        }
        return JsonDocument.Parse(content).RootElement.Clone();
    }
}
