using Zayna.Core.Exceptions;
using ZAYNA.Core.WhatsApp;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.Infrastructure.WhatsApp;

public class MessageSender
{
    private readonly ApplicationDbContext _db;
    private readonly IWhatsAppApi _api;
    private readonly IConfiguration _config;
    private readonly ILogger<MessageSender> _logger;
    public MessageSender(ApplicationDbContext db, IWhatsAppApi api, IConfiguration config, ILogger<MessageSender> logger)
    { _db = db; _api = api; _config = config; _logger = logger; }

    /// <summary>Stores the message first, then sends it. Never retried automatically, to avoid duplicates.</summary>
    public async Task<WhatsAppMessage> SendAsync(WhatsAppConnection connection, WhatsAppConversation conversation, MessageAuthor author,
        string text, CancellationToken ct, IReadOnlyList<ReplyButton>? buttons = null, string? bookingEvent = null)
    {
        var message = new WhatsAppMessage
        {
            Id = Guid.NewGuid(), SalonId = conversation.SalonId, ConversationId = conversation.Id, Author = author,
            Text = text, Status = DeliveryStatus.Pending, CreatedAt = DateTime.UtcNow, BookingEvent = bookingEvent
        };
        _db.WhatsAppMessages.Add(message);
        conversation.LastMessageAt = message.CreatedAt;
        await _db.SaveChangesAsync(ct);
        try
        {
            if (connection.SalonId != conversation.SalonId) throw new InvalidOperationException("Tenant mismatch.");
            var token = TokenKeys.Read(connection.EncryptedAccessToken!, _config, connection.SalonId);
            message.WamId = await _api.SendAsync(connection.PhoneNumberId, token, conversation.PhoneNumber, conversation.ContactKey, text, buttons, ct);
            message.Status = DeliveryStatus.Sent;
        }
        catch (Exception ex)
        {
            message.Status = DeliveryStatus.Failed;
            message.Error = ex is AppException app ? Truncate(app.Message) : "Could not reach WhatsApp.";
            if (ex is AppException { Code: "META_TOKEN_INVALID" })
            {
                var stored = await _db.WhatsAppConnections.FirstOrDefaultAsync(c => c.Id == connection.Id, CancellationToken.None);
                if (stored != null) stored.TokenInvalidAt = DateTime.UtcNow; // shown to the owner as "reconnect"
            }
            _logger.LogWarning("WhatsApp send failed for conversation {ConversationId}: {Error}", conversation.Id, ex.GetType().Name);
        }
        await _db.SaveChangesAsync(CancellationToken.None);
        return message;
    }

    private static string Truncate(string s) => s.Length > 500 ? s[..500] : s;
}

/// <summary>Stores verified webhook events. Safe to run twice for the same event.</summary>
public class WebhookIngest
{
    private readonly ApplicationDbContext _db;
    public WebhookIngest(ApplicationDbContext db) => _db = db;

    public async Task StoreAsync(byte[] body, CancellationToken ct)
    {
        var (messages, statuses) = WebhookParser.Parse(body);
        foreach (var m in messages)
        {
            // One insert at a time per number, so redeliveries never hit the unique indexes (whose errors quote ids).
            using var gate = await Gate.EnterAsync("ingest:" + m.PhoneNumberId, ct);
            await StoreMessageAsync(m, ct);
        }
        foreach (var s in statuses) await StoreStatusAsync(s, ct);
        foreach (var wabaId in WebhookParser.RemovedAccounts(body))
        {
            var ended = await _db.WhatsAppConnections
                .Where(c => c.WabaId == wabaId && c.Status == ConnectionStatus.Connected && c.TokenInvalidAt == null).ToListAsync(ct);
            foreach (var c in ended) c.TokenInvalidAt = DateTime.UtcNow; // shown as "reconnect"; chats go to staff
            await _db.SaveChangesAsync(ct);
        }
    }

    private Task<WhatsAppConnection?> ConnectionAsync(string phoneNumberId, CancellationToken ct) =>
        _db.WhatsAppConnections.AsNoTracking().FirstOrDefaultAsync(
            c => c.PhoneNumberId == phoneNumberId && c.Status == ConnectionStatus.Connected, ct);

    private async Task StoreMessageAsync(InboundMessage m, CancellationToken ct)
    {
        var connection = await ConnectionAsync(m.PhoneNumberId, ct);
        if (connection == null || await _db.WhatsAppMessages.AnyAsync(x => x.WamId == m.WamId, ct)) return;

        var salonId = connection.SalonId;
        var conversation = await _db.WhatsAppConversations.FirstOrDefaultAsync(c => c.SalonId == salonId && c.ContactKey == m.ContactKey, ct);
        if (conversation == null && m.Phone != null)
        {
            // A contact first seen by phone number only, now identified by BSUID: keep the same conversation.
            conversation = await _db.WhatsAppConversations.FirstOrDefaultAsync(c => c.SalonId == salonId && c.ContactKey == m.Phone, ct);
            if (conversation != null) conversation.ContactKey = m.ContactKey;
        }
        var now = DateTime.UtcNow;
        if (conversation == null)
        {
            conversation = new WhatsAppConversation { Id = Guid.NewGuid(), SalonId = salonId, ContactKey = m.ContactKey, CreatedAt = now };
            _db.WhatsAppConversations.Add(conversation);
        }
        conversation.PhoneNumber = m.Phone ?? conversation.PhoneNumber;
        conversation.ContactName = m.ContactName is { Length: > 200 } n ? n[..200] : m.ContactName ?? conversation.ContactName;
        conversation.LastInboundAt = now;
        conversation.LastMessageAt = now;
        conversation.UnreadCount++;
        _db.WhatsAppMessages.Add(new WhatsAppMessage
        {
            Id = Guid.NewGuid(), SalonId = salonId, ConversationId = conversation.Id, Author = MessageAuthor.Customer,
            WamId = m.WamId, Type = m.Type.Length > 30 ? m.Type[..30] : m.Type, Text = m.Text, ReplyId = m.ReplyId,
            Status = DeliveryStatus.Received, CreatedAt = now
        });
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            // A concurrent delivery of the same event won the unique index: fine. Anything else: fail so Meta retries.
            if (!await _db.WhatsAppMessages.AnyAsync(x => x.WamId == m.WamId, ct)) throw;
        }
    }

    private async Task StoreStatusAsync(StatusUpdate s, CancellationToken ct)
    {
        var connection = await ConnectionAsync(s.PhoneNumberId, ct);
        if (connection == null) return;
        var message = await _db.WhatsAppMessages.FirstOrDefaultAsync(x => x.WamId == s.WamId && x.SalonId == connection.SalonId, ct);
        if (message == null) return;
        var next = s.Status switch
        {
            "sent" => DeliveryStatus.Sent, "delivered" => DeliveryStatus.Delivered, "read" => DeliveryStatus.Read,
            "failed" => DeliveryStatus.Failed, _ => (DeliveryStatus?)null
        };
        // Events arrive out of order: only move forward.
        if (next == DeliveryStatus.Failed && message.Status <= DeliveryStatus.Sent)
        { message.Status = DeliveryStatus.Failed; message.Error = s.Error is { Length: > 500 } e ? e[..500] : s.Error; }
        else if (next is { } n && n != DeliveryStatus.Failed && message.Status != DeliveryStatus.Failed && n > message.Status)
            message.Status = n;
        else return;
        await _db.SaveChangesAsync(ct);
    }
}
