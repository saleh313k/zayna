namespace ZAYNA.Core.WhatsApp;

public enum ConnectionStatus { Disconnected = 0, Connected = 1 }
public enum ConversationMode { Assistant = 0, Human = 1 }
public enum MessageAuthor { Customer = 0, Assistant = 1, Staff = 2 }
public enum DeliveryStatus { Received = 0, Pending = 1, Sent = 2, Delivered = 3, Read = 4, Failed = 5 }

public class WhatsAppConnection
{
    public Guid Id { get; set; }
    public Guid SalonId { get; set; }
    public string WabaId { get; set; } = "";
    public string PhoneNumberId { get; set; } = "";
    public string? DisplayPhoneNumber { get; set; }
    public string? VerifiedName { get; set; }
    public string? EncryptedAccessToken { get; set; }
    public ConnectionStatus Status { get; set; }
    /// <summary>Set when Meta reports the token expired or revoked; cleared by reconnecting.</summary>
    public DateTime? TokenInvalidAt { get; set; }
    public bool AssistantEnabled { get; set; }
    /// <summary>"auto", "en" or "ar".</summary>
    public string Language { get; set; } = "auto";
    public string? CustomInstructions { get; set; }
    public string? BusinessInfo { get; set; }
    public bool AllowBooking { get; set; } = true;
    public bool AllowCancel { get; set; } = true;
    public bool AllowReschedule { get; set; } = true;
    public DateTime ConnectedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class WhatsAppConversation
{
    public Guid Id { get; set; }
    public Guid SalonId { get; set; }
    /// <summary>Business-scoped user id (BSUID); the wa_id only for payloads that carry no BSUID.</summary>
    public string ContactKey { get; set; } = "";
    public string? PhoneNumber { get; set; }
    public string? ContactName { get; set; }
    public Guid? CustomerId { get; set; }
    public ConversationMode Mode { get; set; }
    public string Language { get; set; } = "en";
    public string? PendingActionJson { get; set; }
    public int UnreadCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime LastMessageAt { get; set; }
    public DateTime? LastInboundAt { get; set; }
}

public class WhatsAppMessage
{
    public Guid Id { get; set; }
    public Guid SalonId { get; set; }
    public Guid ConversationId { get; set; }
    public MessageAuthor Author { get; set; }
    public string? WamId { get; set; }
    public string Type { get; set; } = "text";
    public string Text { get; set; } = "";
    public string? ReplyId { get; set; }
    public DeliveryStatus Status { get; set; }
    public string? Error { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
    /// <summary>Set on the confirmation message of a booking the assistant actually completed: "created", "rescheduled" or "cancelled".</summary>
    public string? BookingEvent { get; set; }
}
