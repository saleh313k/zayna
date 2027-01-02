using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Zayna.Core.Exceptions;
using ZAYNA.Core.WhatsApp;
using ZAYNA.Infrastructure.Data;
using ZAYNA.Infrastructure.WhatsApp;

namespace Zayna.API.Controllers
{
    public record ConnectWhatsAppRequest(string? Code, string? WabaId, string? PhoneNumberId, string? State, string? Pin);
    public record AssistantSettingsRequest(bool AssistantEnabled, string? Language, string? CustomInstructions,
        string? BusinessInfo, bool AllowBooking, bool AllowCancel, bool AllowReschedule);
    public record StaffReplyRequest(string? Text);

    /// <summary>The signed-in owner's WhatsApp. As in OwnerController, no salon id is ever taken from the request.</summary>
    [Authorize(Roles = "Salon")]
    [ApiController]
    [Route("api/owner/whatsapp")]
    public class OwnerWhatsAppController : ControllerBase
    {
        private const int PageSize = 30;
        private readonly ApplicationDbContext _db;
        private readonly IWhatsAppApi _api;
        private readonly IAiChatClient _ai;
        private readonly MessageSender _sender;
        private readonly IConfiguration _config;

        public OwnerWhatsAppController(ApplicationDbContext db, IWhatsAppApi api, IAiChatClient ai, MessageSender sender, IConfiguration config)
        { _db = db; _api = api; _ai = ai; _sender = sender; _config = config; }

        private async Task<Guid> SalonIdAsync()
        {
            var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            if (Guid.TryParse(value, out var userId))
            {
                var id = await _db.Salons.AsNoTracking().Where(s => s.UserId == userId).Select(s => (Guid?)s.Id).FirstOrDefaultAsync();
                if (id != null) return id.Value;
            }
            throw new AppException("SALON_NOT_FOUND", "No salon is registered for this account.", 404);
        }

        private bool MetaConfigured => new[] { "AppId", "AppSecret", "EmbeddedSignupConfigId", "VerifyToken", "TokenEncryptionKey" }
            .All(k => !string.IsNullOrWhiteSpace(_config[$"WhatsApp:{k}"])) && ValidKey();

        private bool ValidKey()
        {
            try { _ = Key; return true; }
            catch (InvalidOperationException) { return false; }
        }

        private async Task RequireVerifiedAsync(Guid salonId)
        {
            if (!await _db.Salons.AsNoTracking().AnyAsync(s => s.Id == salonId && s.IsVerified))
                throw new AppException("SALON_NOT_VERIFIED", "ZAYNA has to verify your salon before you can use the assistant.", 409);
        }

        private byte[] Key => TokenCipher.ParseKey(_config["WhatsApp:TokenEncryptionKey"]);

        private Task<WhatsAppConnection?> ConnectionAsync(Guid salonId) =>
            _db.WhatsAppConnections.FirstOrDefaultAsync(c => c.SalonId == salonId);

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            var salonId = await SalonIdAsync();
            var c = await ConnectionAsync(salonId);
            return Ok(new
            {
                success = true,
                metaConfigured = MetaConfigured,
                aiConfigured = _ai.IsConfigured,
                salonVerified = await _db.Salons.AsNoTracking().AnyAsync(s => s.Id == salonId && s.IsVerified),
                signup = MetaConfigured ? new
                {
                    appId = _config["WhatsApp:AppId"], configId = _config["WhatsApp:EmbeddedSignupConfigId"],
                    graphVersion = _config["WhatsApp:GraphVersion"] ?? "v27.0",
                    state = SignupState.Create(salonId, DateTimeOffset.UtcNow, Key)
                } : null,
                connection = c == null ? null : new
                {
                    connected = c.Status == ConnectionStatus.Connected, c.DisplayPhoneNumber, c.VerifiedName, c.WabaId, c.PhoneNumberId,
                    c.ConnectedAt, c.AssistantEnabled, c.Language, c.CustomInstructions, c.BusinessInfo,
                    c.AllowBooking, c.AllowCancel, c.AllowReschedule,
                    needsReconnect = c.Status == ConnectionStatus.Connected && c.TokenInvalidAt != null
                },
                retentionDays = Retention.Days(_config)
            });
        }

        [HttpPost("connect")]
        public async Task<IActionResult> Connect([FromBody] ConnectWhatsAppRequest r, CancellationToken ct)
        {
            var salonId = await SalonIdAsync();
            await RequireVerifiedAsync(salonId);
            if (!MetaConfigured) throw new AppException("WHATSAPP_NOT_CONFIGURED", "WhatsApp is not set up on this server yet.", 503);
            if (!SignupState.IsValid(r.State, salonId, DateTimeOffset.UtcNow, Key))
                throw new AppException("INVALID_STATE", "The connection attempt expired. Reload the page and try again.");
            if (string.IsNullOrWhiteSpace(r.Code) || string.IsNullOrWhiteSpace(r.WabaId) || string.IsNullOrWhiteSpace(r.PhoneNumberId))
                throw new AppException("VALIDATION_FAILED", "Meta did not return a complete signup. Please try again.");

            var token = await _api.ExchangeCodeAsync(r.Code, ct);
            // The ids come from the browser: the exchanged token must itself have access to them.
            var phone = (await _api.GetPhoneNumbersAsync(r.WabaId, token, ct)).FirstOrDefault(p => p.Id == r.PhoneNumberId)
                ?? throw new AppException("PHONE_NOT_IN_ACCOUNT", "That phone number does not belong to the connected account.", 403);
            if (await _db.WhatsAppConnections.AnyAsync(c => c.PhoneNumberId == phone.Id && c.SalonId != salonId && c.Status == ConnectionStatus.Connected, ct))
                throw new AppException("PHONE_IN_USE", "This number is already connected to another salon.", 409);

            await _api.SubscribeAsync(r.WabaId, token, ct);
            if (!string.IsNullOrWhiteSpace(r.Pin))
            {
                if (r.Pin.Length != 6 || !r.Pin.All(char.IsAsciiDigit)) throw new AppException("VALIDATION_FAILED", "The PIN must be 6 digits.");
                await _api.RegisterAsync(phone.Id, r.Pin, token, ct);
            }

            var connection = await ConnectionAsync(salonId);
            if (connection == null)
            {
                connection = new WhatsAppConnection { Id = Guid.NewGuid(), SalonId = salonId };
                _db.WhatsAppConnections.Add(connection);
            }
            connection.WabaId = r.WabaId;
            connection.PhoneNumberId = phone.Id;
            connection.DisplayPhoneNumber = phone.DisplayPhoneNumber;
            connection.VerifiedName = phone.VerifiedName;
            connection.EncryptedAccessToken = TokenCipher.Encrypt(token, Key, salonId);
            connection.Status = ConnectionStatus.Connected;
            connection.TokenInvalidAt = null;
            connection.ConnectedAt = connection.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return Ok(new { success = true });
        }

        [HttpPost("disconnect")]
        public async Task<IActionResult> Disconnect(CancellationToken ct)
        {
            var salonId = await SalonIdAsync();
            var c = await ConnectionAsync(salonId);
            if (c == null) return Ok(new { success = true });
            // Unsubscribing is per business account, so only when no other salon shares it.
            if (c.EncryptedAccessToken != null && !await _db.WhatsAppConnections.AnyAsync(
                    o => o.WabaId == c.WabaId && o.SalonId != salonId && o.Status == ConnectionStatus.Connected, ct))
            {
                try { await _api.UnsubscribeAsync(c.WabaId, TokenKeys.Read(c.EncryptedAccessToken, _config, salonId), ct); }
                catch (Exception ex) when (ex is AppException or HttpRequestException or InvalidOperationException or System.Security.Cryptography.CryptographicException)
                { /* Still disconnect locally: incoming events for a disconnected number are ignored. */ }
            }
            c.Status = ConnectionStatus.Disconnected;
            c.EncryptedAccessToken = null;
            c.AssistantEnabled = false;
            c.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return Ok(new { success = true });
        }

        [HttpPut("settings")]
        public async Task<IActionResult> UpdateSettings([FromBody] AssistantSettingsRequest r)
        {
            var c = await ConnectionAsync(await SalonIdAsync())
                ?? throw new AppException("NOT_CONNECTED", "Connect WhatsApp first.", 409);
            if (r.Language is not ("auto" or "en" or "ar")) throw new AppException("VALIDATION_FAILED", "Language must be auto, en or ar.");
            if (r.CustomInstructions?.Length > 2000 || r.BusinessInfo?.Length > 4000)
                throw new AppException("VALIDATION_FAILED", "Instructions are limited to 2000 characters and business information to 4000.");
            if (r.AssistantEnabled && (c.Status != ConnectionStatus.Connected || !_ai.IsConfigured))
                throw new AppException("CANNOT_ENABLE", "The assistant needs a connected number and a configured AI provider.", 409);
            if (r.AssistantEnabled) await RequireVerifiedAsync(c.SalonId);
            c.AssistantEnabled = r.AssistantEnabled;
            c.Language = r.Language;
            c.CustomInstructions = r.CustomInstructions?.Trim();
            c.BusinessInfo = r.BusinessInfo?.Trim();
            c.AllowBooking = r.AllowBooking;
            c.AllowCancel = r.AllowCancel;
            c.AllowReschedule = r.AllowReschedule;
            c.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return Ok(new { success = true });
        }

        [HttpGet("conversations")]
        public async Task<IActionResult> Conversations([FromQuery] bool waiting = false, [FromQuery] int page = 1)
        {
            var salonId = await SalonIdAsync();
            var query = _db.WhatsAppConversations.AsNoTracking().Where(c => c.SalonId == salonId);
            if (waiting) query = query.Where(c => c.Mode == ConversationMode.Human);
            var rows = await query.OrderByDescending(c => c.LastMessageAt)
                .Skip((Math.Clamp(page, 1, 1000) - 1) * PageSize).Take(PageSize + 1).ToListAsync();
            return Ok(new
            {
                success = true,
                hasMore = rows.Count > PageSize,
                conversations = rows.Take(PageSize).Select(c => new
                { c.Id, c.ContactName, c.PhoneNumber, human = c.Mode == ConversationMode.Human, c.UnreadCount, lastMessageAt = Utc(c.LastMessageAt) })
            });
        }

        /// <summary>404 for another salon's conversation, so ids reveal nothing.</summary>
        private async Task<WhatsAppConversation> OwnedAsync(Guid id)
        {
            var salonId = await SalonIdAsync();
            return await _db.WhatsAppConversations.FirstOrDefaultAsync(c => c.Id == id && c.SalonId == salonId)
                ?? throw new AppException("NOT_FOUND", "Conversation not found.", 404);
        }

        [HttpGet("conversations/{id:guid}/messages")]
        public async Task<IActionResult> Messages(Guid id)
        {
            var c = await OwnedAsync(id);
            var rows = await _db.WhatsAppMessages.AsNoTracking().Where(m => m.ConversationId == c.Id && m.SalonId == c.SalonId)
                .OrderByDescending(m => m.CreatedAt).Take(200).ToListAsync();
            rows.Reverse();
            if (c.UnreadCount != 0) { c.UnreadCount = 0; await _db.SaveChangesAsync(); }
            return Ok(new
            {
                success = true,
                human = c.Mode == ConversationMode.Human,
                canReply = c.LastInboundAt > DateTime.UtcNow.AddHours(-24),
                messages = rows.Select(m => new
                { m.Id, author = (int)m.Author, m.Type, m.Text, status = (int)m.Status, m.Error, m.BookingEvent, createdAt = Utc(m.CreatedAt) })
            });
        }

        [HttpPost("conversations/{id:guid}/takeover")]
        public Task<IActionResult> TakeOver(Guid id) => SetModeAsync(id, ConversationMode.Human);

        [HttpPost("conversations/{id:guid}/release")]
        public Task<IActionResult> Release(Guid id) => SetModeAsync(id, ConversationMode.Assistant);

        private async Task<IActionResult> SetModeAsync(Guid id, ConversationMode mode)
        {
            await OwnedAsync(id); // ownership first, so a foreign id never takes a gate
            using var gate = await Gate.EnterAsync(id.ToString());
            var c = await OwnedAsync(id);
            c.Mode = mode;
            c.PendingActionJson = null;
            await _db.SaveChangesAsync();
            return Ok(new { success = true });
        }

        [HttpPost("conversations/{id:guid}/reply")]
        public async Task<IActionResult> Reply(Guid id, [FromBody] StaffReplyRequest r, CancellationToken ct)
        {
            await OwnedAsync(id);
            using var gate = await Gate.EnterAsync(id.ToString(), ct);
            var c = await OwnedAsync(id);
            var text = r.Text?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length > 4096) throw new AppException("VALIDATION_FAILED", "Write a message of up to 4096 characters.");
            if (!(c.LastInboundAt > DateTime.UtcNow.AddHours(-24)))
                throw new AppException("WINDOW_CLOSED", "WhatsApp only allows free-form replies within 24 hours of the customer's last message.", 409);
            var connection = await ConnectionAsync(c.SalonId);
            if (connection?.Status != ConnectionStatus.Connected) throw new AppException("NOT_CONNECTED", "Connect WhatsApp first.", 409);
            // Replying takes the conversation over, so the assistant cannot talk over the employee.
            c.Mode = ConversationMode.Human;
            c.PendingActionJson = null;
            var sent = await _sender.SendAsync(connection, c, MessageAuthor.Staff, text, ct);
            if (sent.Status == DeliveryStatus.Failed) throw new AppException("SEND_FAILED", sent.Error ?? "The message was not sent.", 502);
            return Ok(new { success = true });
        }

        /// <summary>Erasure request: deletes the chat and anonymises the WhatsApp customer record.</summary>
        [HttpDelete("conversations/{id:guid}")]
        public async Task<IActionResult> Erase(Guid id, CancellationToken ct)
        {
            await OwnedAsync(id);
            using var gate = await Gate.EnterAsync(id.ToString(), ct);
            await Retention.EraseAsync(_db, await OwnedAsync(id), ct);
            return Ok(new { success = true });
        }

        [HttpGet("stats")]
        public async Task<IActionResult> Stats()
        {
            var salonId = await SalonIdAsync();
            var since = DateTime.UtcNow.AddDays(-30);
            var messages = _db.WhatsAppMessages.AsNoTracking().Where(m => m.SalonId == salonId && m.CreatedAt >= since);
            var conversations = _db.WhatsAppConversations.AsNoTracking().Where(c => c.SalonId == salonId);
            return Ok(new
            {
                success = true,
                activeConversations = await conversations.CountAsync(c => c.LastMessageAt >= since),
                waitingForStaff = await conversations.CountAsync(c => c.Mode == ConversationMode.Human),
                received = await messages.CountAsync(m => m.Author == MessageAuthor.Customer),
                sentByAssistant = await messages.CountAsync(m => m.Author == MessageAuthor.Assistant),
                sentByStaff = await messages.CountAsync(m => m.Author == MessageAuthor.Staff),
                bookingsCreated = await messages.CountAsync(m => m.BookingEvent == "created")
            });
        }

        // SQL Server returns unspecified-kind dates; mark them UTC so the browser converts correctly.
        private static DateTime Utc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);
    }
}
