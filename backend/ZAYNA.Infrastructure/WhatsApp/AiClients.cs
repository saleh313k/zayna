using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using ZAYNA.Core.WhatsApp;

namespace ZAYNA.Infrastructure.WhatsApp;

/// <summary>Base for HTTP providers. Config: Ai:Provider, Ai:ApiKey, Ai:Model, optional Ai:BaseUrl.</summary>
public abstract class HttpAiClient : IAiChatClient
{
    private readonly IHttpClientFactory _http;
    protected readonly IConfiguration Config;
    protected HttpAiClient(IHttpClientFactory http, IConfiguration config) { _http = http; Config = config; }

    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(2);
    public bool IsConfigured => !string.IsNullOrWhiteSpace(Config["Ai:ApiKey"]) && !string.IsNullOrWhiteSpace(Config["Ai:Model"]);
    protected string BaseUrl(string fallback) => Config["Ai:BaseUrl"] is { Length: > 0 } url ? url.TrimEnd('/') : fallback;
    public abstract Task<AiReply> CompleteAsync(string system, IReadOnlyList<AiTurn> turns, IReadOnlyList<AiToolSpec> tools, CancellationToken ct);

    protected async Task<JsonElement> PostAsync(string url, JsonNode body, Action<HttpRequestMessage> auth, CancellationToken ct)
    {
        using var client = _http.CreateClient("whatsapp-ai");
        for (var attempt = 0; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
            auth(request);
            using var response = await client.SendAsync(request, ct);
            var status = (int)response.StatusCode;
            if (response.IsSuccessStatusCode) return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
            // One retry for overload; after that the caller hands the conversation to staff.
            if (attempt > 0 || (status != 429 && status < 500)) throw new HttpRequestException($"AI provider returned {status}.");
            await Task.Delay(RetryDelay, ct);
        }
    }
}

public class AnthropicAiClient : HttpAiClient
{
    public AnthropicAiClient(IHttpClientFactory http, IConfiguration config) : base(http, config) { }

    public override async Task<AiReply> CompleteAsync(string system, IReadOnlyList<AiTurn> turns, IReadOnlyList<AiToolSpec> tools, CancellationToken ct)
    {
        var messages = new JsonArray();
        JsonArray? last = null; var lastRole = "";
        foreach (var turn in turns)
        {
            var role = turn.Role == "assistant" ? "assistant" : "user";
            if (role != lastRole) { last = new JsonArray(); lastRole = role; messages.Add(new JsonObject { ["role"] = role, ["content"] = last }); }
            if (turn.Role == "tool")
                last!.Add(new JsonObject { ["type"] = "tool_result", ["tool_use_id"] = turn.ToolCallId, ["content"] = turn.Text });
            else
            {
                if (!string.IsNullOrEmpty(turn.Text)) last!.Add(new JsonObject { ["type"] = "text", ["text"] = turn.Text });
                foreach (var c in turn.ToolCalls ?? Array.Empty<AiToolCall>())
                    last!.Add(new JsonObject { ["type"] = "tool_use", ["id"] = c.Id, ["name"] = c.Name, ["input"] = JsonNode.Parse(c.ArgumentsJson) });
            }
        }
        var body = new JsonObject
        {
            ["model"] = Config["Ai:Model"], ["max_tokens"] = 1024, ["system"] = system, ["messages"] = messages,
            ["tools"] = new JsonArray(tools.Select(t => (JsonNode)new JsonObject
            { ["name"] = t.Name, ["description"] = t.Description, ["input_schema"] = JsonNode.Parse(t.ParametersJsonSchema) }).ToArray())
        };
        var json = await PostAsync($"{BaseUrl("https://api.anthropic.com")}/v1/messages", body, r =>
        {
            r.Headers.Add("x-api-key", Config["Ai:ApiKey"]);
            r.Headers.Add("anthropic-version", "2023-06-01");
        }, ct);

        var text = new List<string>(); var calls = new List<AiToolCall>();
        foreach (var block in json.GetProperty("content").EnumerateArray())
        {
            var type = block.GetProperty("type").GetString();
            if (type == "text") text.Add(block.GetProperty("text").GetString() ?? "");
            else if (type == "tool_use")
                calls.Add(new AiToolCall(block.GetProperty("id").GetString()!, block.GetProperty("name").GetString()!, block.GetProperty("input").GetRawText()));
        }
        return new AiReply(string.Join("\n", text), calls);
    }
}

/// <summary>Any OpenAI-compatible /chat/completions endpoint.</summary>
public class OpenAiCompatibleClient : HttpAiClient
{
    public OpenAiCompatibleClient(IHttpClientFactory http, IConfiguration config) : base(http, config) { }

    public override async Task<AiReply> CompleteAsync(string system, IReadOnlyList<AiTurn> turns, IReadOnlyList<AiToolSpec> tools, CancellationToken ct)
    {
        var messages = new JsonArray(new JsonObject { ["role"] = "system", ["content"] = system });
        foreach (var turn in turns)
        {
            var m = new JsonObject { ["role"] = turn.Role, ["content"] = turn.Text ?? "" };
            if (turn.Role == "tool") m["tool_call_id"] = turn.ToolCallId;
            if (turn.ToolCalls is { Count: > 0 })
                m["tool_calls"] = new JsonArray(turn.ToolCalls.Select(c => (JsonNode)new JsonObject
                { ["id"] = c.Id, ["type"] = "function", ["function"] = new JsonObject { ["name"] = c.Name, ["arguments"] = c.ArgumentsJson } }).ToArray());
            messages.Add(m);
        }
        var body = new JsonObject
        {
            ["model"] = Config["Ai:Model"], ["messages"] = messages,
            ["tools"] = new JsonArray(tools.Select(t => (JsonNode)new JsonObject
            { ["type"] = "function", ["function"] = new JsonObject { ["name"] = t.Name, ["description"] = t.Description, ["parameters"] = JsonNode.Parse(t.ParametersJsonSchema) } }).ToArray())
        };
        var json = await PostAsync($"{BaseUrl("https://api.openai.com/v1")}/chat/completions", body,
            r => r.Headers.Authorization = new("Bearer", Config["Ai:ApiKey"]), ct);

        var message = json.GetProperty("choices")[0].GetProperty("message");
        var text = message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String ? content.GetString() : null;
        var calls = new List<AiToolCall>();
        if (message.TryGetProperty("tool_calls", out var tc) && tc.ValueKind == JsonValueKind.Array)
            foreach (var c in tc.EnumerateArray())
                calls.Add(new AiToolCall(c.GetProperty("id").GetString()!, c.GetProperty("function").GetProperty("name").GetString()!,
                    c.GetProperty("function").GetProperty("arguments").GetString() ?? "{}"));
        return new AiReply(text, calls);
    }
}
