using System.Text.Json;

namespace ZAYNA.Core.WhatsApp;

public record AiToolSpec(string Name, string Description, string ParametersJsonSchema);
public record AiToolCall(string Id, string Name, string ArgumentsJson);
/// <summary>Role is "user", "assistant" or "tool".</summary>
public record AiTurn(string Role, string? Text, IReadOnlyList<AiToolCall>? ToolCalls = null, string? ToolCallId = null);
public record AiReply(string? Text, IReadOnlyList<AiToolCall> ToolCalls);

/// <summary>Provider-independent chat model with tool calling.</summary>
public interface IAiChatClient
{
    bool IsConfigured { get; }
    Task<AiReply> CompleteAsync(string system, IReadOnlyList<AiTurn> turns, IReadOnlyList<AiToolSpec> tools, CancellationToken ct);
}

public record WhatsAppPhone(string Id, string? DisplayPhoneNumber, string? VerifiedName);
public record ReplyButton(string Id, string Title);

/// <summary>The official Meta Cloud API.</summary>
public interface IWhatsAppApi
{
    Task<string> ExchangeCodeAsync(string code, CancellationToken ct);
    Task<IReadOnlyList<WhatsAppPhone>> GetPhoneNumbersAsync(string wabaId, string token, CancellationToken ct);
    Task SubscribeAsync(string wabaId, string token, CancellationToken ct);
    Task UnsubscribeAsync(string wabaId, string token, CancellationToken ct);
    Task RegisterAsync(string phoneNumberId, string pin, string token, CancellationToken ct);
    /// <summary>Sends text (with optional reply buttons) to a phone number or BSUID. Returns the wamid.</summary>
    Task<string> SendAsync(string phoneNumberId, string token, string? phone, string contactKey, string text,
        IReadOnlyList<ReplyButton>? buttons, CancellationToken ct);
}
