using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using Zayna.API.Controllers;
using Zayna.Core.Exceptions;
using Zayna.Core.Interfaces;
using Zayna.Infrastructure.Data;
using ZAYNA.Core.Entities;
using ZAYNA.Core.Enums;
using ZAYNA.Core.Interfaces;
using ZAYNA.Core.WhatsApp;
using ZAYNA.Infrastructure.Data;
using ZAYNA.Infrastructure.Services;
using ZAYNA.Infrastructure.WhatsApp;

namespace ZAYNA.Tests;

// The AI model and Meta are scripted fakes. The database, booking engine, webhook handling and controllers are real.
// These tests say nothing about how well a real model understands Arabic or English.
public class WhatsAppFlowTests
{
    [SqlFact]
    public async Task Arabic_booking_for_a_customer_without_a_phone_number()
    {
        await using var w = await World.CreateAsync();
        w.Ai.Script.Enqueue(w.Book("10:00"));
        await w.SayAsync("OM.sara", "أريد قص شعر بعد غد الساعة 10");
        Assert.Equal(0, await w.CountBookingsAsync());
        Assert.Contains("يرجى تأكيد الحجز", w.Api.Last.Text);
        Assert.Null(w.Api.Last.Phone);

        await w.SayAsync("OM.sara", "نعم");
        var booking = await w.Db().Bookings.AsNoTracking().SingleAsync();
        Assert.Equal(w.SalonId, booking.SalonId);
        Assert.Contains(booking.BookingNumber!, w.Api.Last.Text);
        Assert.Contains("تم الحجز", w.Api.Last.Text);
    }

    [SqlFact]
    public async Task English_booking_by_button_then_move_and_cancel()
    {
        await using var w = await World.CreateAsync();
        w.Ai.Script.Enqueue(w.Book("10:00"));
        await w.SayAsync("OM.tom", "A haircut at 10 please");
        await w.SayAsync("OM.tom", "Confirm", w.Api.Last.Buttons![0].Id);
        var id = (await w.Db().Bookings.AsNoTracking().SingleAsync()).Id;

        w.Ai.Script.Enqueue(World.Call("RescheduleBooking", new { bookingId = id, date = w.Date, time = "10:30" }));
        await w.SayAsync("OM.tom", "move it half an hour later");
        await w.SayAsync("OM.tom", "yes");
        Assert.Equal(new TimeSpan(10, 30, 0), (await w.Db().Bookings.AsNoTracking().SingleAsync()).StartTime);

        w.Ai.Script.Enqueue(World.Call("CancelBooking", new { bookingId = id }));
        await w.SayAsync("OM.tom", "cancel it");
        await w.SayAsync("OM.tom", "yes");
        Assert.Equal(BookingStatus.Cancelled, (await w.Db().Bookings.AsNoTracking().SingleAsync()).Status);
    }

    [SqlFact]
    public async Task Duplicate_webhooks_and_bundled_messages_do_not_book()
    {
        await using var w = await World.CreateAsync();
        w.Ai.Script.Enqueue(w.Book("11:00"));
        await w.SayAsync("OM.a", "book 11");
        // "yes" followed by a correction before processing: not a confirmation.
        await w.IngestAsync("OM.a", "yes");
        await w.IngestAsync("OM.a", "actually make it later");
        await w.ProcessAsync();
        Assert.Equal(0, await w.CountBookingsAsync());

        w.Ai.Script.Enqueue(w.Book("11:00"));
        await w.SayAsync("OM.a", "no, 11 is fine");
        var confirm = World.Hook("OM.a", "yes", null, "wamid.same");
        await Task.WhenAll(w.PostAsync(confirm), w.PostAsync(confirm), w.PostAsync(confirm));
        await w.ProcessAsync();
        await w.PostAsync(confirm);
        await w.ProcessAsync();
        Assert.Equal(1, await w.CountBookingsAsync());
    }

    [SqlFact]
    public async Task Two_customers_confirming_the_same_slot_get_one_booking()
    {
        await using var w = await World.CreateAsync();
        w.Ai.Script.Enqueue(w.Book("12:00"));
        await w.SayAsync("OM.one", "12 please");
        w.Ai.Script.Enqueue(w.Book("12:00"));
        await w.SayAsync("OM.two", "12 please");
        await w.IngestAsync("OM.one", "yes");
        await w.IngestAsync("OM.two", "yes");
        var ids = await w.Db().WhatsAppConversations.AsNoTracking().Select(c => c.Id).ToListAsync();
        await Task.WhenAll(ids.Select(w.ProcessOneAsync)); // genuinely concurrent: the database lock decides
        Assert.Equal(1, await w.CountBookingsAsync());
        Assert.Contains(w.Api.Sent, m => m.Text.StartsWith("That could not be completed"));
    }

    [SqlFact]
    public async Task Staff_takeover_while_the_model_is_thinking_silences_it()
    {
        await using var w = await World.CreateAsync();
        await w.SayAsync("OM.b", "hello");
        var id = (await w.Db().WhatsAppConversations.AsNoTracking().SingleAsync()).Id;
        var sent = w.Api.Sent.Count;
        w.Ai.WhileThinking = async () => Assert.IsType<OkObjectResult>(await w.Owner().Reply(id, new StaffReplyRequest("I am here"), default));
        w.Ai.Script.Enqueue(w.Book("13:00"));
        await w.SayAsync("OM.b", "book 13");
        Assert.Equal(sent + 1, w.Api.Sent.Count); // only the staff message
        Assert.Equal("I am here", w.Api.Last.Text);
        var c = await w.Db().WhatsAppConversations.AsNoTracking().SingleAsync();
        Assert.Equal(ConversationMode.Human, c.Mode);
        Assert.Null(c.PendingActionJson);

        var calls = w.Ai.Calls;
        await w.SayAsync("OM.b", "are you there?");
        Assert.Equal(calls, w.Ai.Calls);
        await w.Owner().Release(id);
        await w.SayAsync("OM.b", "thanks");
        Assert.Equal(calls + 1, w.Ai.Calls);
    }

    [SqlFact]
    public async Task Provider_failure_hands_over_and_notifies_the_salon()
    {
        await using var w = await World.CreateAsync();
        w.Ai.Fail = true;
        await w.SayAsync("OM.c", "مرحبا");
        Assert.Equal(ConversationMode.Human, (await w.Db().WhatsAppConversations.AsNoTracking().SingleAsync()).Mode);
        Assert.Contains("حوّلت", w.Api.Last.Text);
        Assert.Single(await w.Db().Notifications.AsNoTracking().ToListAsync());
    }

    [SqlFact]
    public async Task Invented_confirmation_is_never_sent()
    {
        await using var w = await World.CreateAsync();
        w.Ai.Script.Enqueue(new AiReply("I've booked you for 10:00.", Array.Empty<AiToolCall>()));
        w.Ai.Script.Enqueue(new AiReply("تم الحجز", Array.Empty<AiToolCall>()));
        await w.SayAsync("OM.d", "book 10");
        Assert.DoesNotContain(w.Api.Sent, m => m.Text.Contains("booked you") || m.Text == "تم الحجز");
        Assert.Equal(0, await w.CountBookingsAsync());
    }

    [SqlFact]
    public async Task Foreign_salon_sees_nothing_and_erasure_removes_the_chat()
    {
        await using var w = await World.CreateAsync();
        await w.SayAsync("OM.e", "hi, mail me at sara@example.com or 96891234567");
        Assert.DoesNotContain(w.Ai.LastTurns!, t => t.Text!.Contains("sara@") || t.Text.Contains("9689"));
        var id = (await w.Db().WhatsAppConversations.AsNoTracking().SingleAsync()).Id;
        var stranger = await Assert.ThrowsAsync<AppException>(() => w.Owner(w.OtherOwnerId).Messages(id));
        Assert.Equal("NOT_FOUND", stranger.Code);

        await w.Owner().Erase(id, default);
        Assert.Empty(await w.Db().WhatsAppConversations.AsNoTracking().ToListAsync());
        Assert.Empty(await w.Db().WhatsAppMessages.AsNoTracking().ToListAsync());
    }

    [SqlFact]
    public async Task Retention_removes_old_chats_only()
    {
        await using var w = await World.CreateAsync();
        await w.SayAsync("OM.f", "hi");
        Assert.Equal(0, await Retention.PurgeAsync(w.Db(), DateTime.UtcNow.AddDays(-90), default));
        await Retention.PurgeAsync(w.Db(), DateTime.UtcNow.AddMinutes(1), default);
        Assert.Empty(await w.Db().WhatsAppConversations.AsNoTracking().ToListAsync());
    }

    [SqlFact]
    public async Task Webhook_requires_the_right_token_and_signature()
    {
        await using var w = await World.CreateAsync();
        Assert.IsType<ContentResult>(w.Webhook(null, null).Verify("subscribe", "verify-me", "42"));
        Assert.Equal(403, ((StatusCodeResult)w.Webhook(null, null).Verify("subscribe", "wrong", "42")).StatusCode);
        var body = World.Hook("OM.g", "hi", null, "wamid.g");
        Assert.IsType<UnauthorizedResult>(await w.Webhook(body, "sha256=00").Receive(default));
        Assert.Empty(await w.Db().WhatsAppMessages.AsNoTracking().ToListAsync());
    }
}

internal sealed class World : IAsyncDisposable
{
    private const string AppSecret = "app-secret";
    private static int _n;
    private readonly string _database = TestDb.NewName();
    private readonly List<ApplicationDbContext> _contexts = new();
    private IConfiguration _config = null!;
    private Guid _ownerId, _serviceId, _stylistId;

    public Guid SalonId { get; private set; }
    public Guid OtherOwnerId { get; private set; }
    public FakeAi Ai { get; } = new();
    public FakeApi Api { get; } = new();
    public string Date { get; } = DateTime.UtcNow.AddHours(4).Date.AddDays(2).ToString("yyyy-MM-dd");

    public ApplicationDbContext Db()
    {
        var db = TestDb.Context(_database);
        lock (_contexts) _contexts.Add(db);
        return db;
    }

    public static async Task<World> CreateAsync()
    {
        var w = new World();
        var key = RandomNumberGenerator.GetBytes(32);
        w._config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["WhatsApp:TokenEncryptionKey"] = Convert.ToBase64String(key),
            ["WhatsApp:AppSecret"] = AppSecret,
            ["WhatsApp:VerifyToken"] = "verify-me"
        }).Build();
        var db = w.Db();
        await db.Database.MigrateAsync();

        User NewUser(UserRole role) { var u = new User { Id = Guid.NewGuid(), FullName = "Test", Role = role }; db.Users.Add(u); return u; }
        var owner = NewUser(UserRole.Salon);
        var other = NewUser(UserRole.Salon);
        var stylistUser = NewUser(UserRole.Stylist);
        var salon = new Salon { Id = Guid.NewGuid(), UserId = owner.Id, SalonName = "A", IsVerified = true };
        db.Salons.Add(salon);
        db.Salons.Add(new Salon { Id = Guid.NewGuid(), UserId = other.Id, SalonName = "B", IsVerified = true });
        var branch = new Branch { Id = Guid.NewGuid(), SalonId = salon.Id, BranchName = "Qurum", IsActive = true };
        foreach (var day in Enum.GetValues<System.DayOfWeek>())
            branch.WorkingHours.Add(new BranchWorkingHours { Id = Guid.NewGuid(), BranchId = branch.Id, DayOfWeek = day, OpenTime = TimeSpan.FromHours(9), CloseTime = TimeSpan.FromHours(18) });
        db.Branches.Add(branch);
        var service = new Service { Id = Guid.NewGuid(), SalonId = salon.Id, ServiceName = "Haircut", ServiceNameAr = "قص شعر", Price = 5.5m, DurationMinutes = 60, IsActive = true };
        db.Services.Add(service);
        var stylist = new Stylist { Id = Guid.NewGuid(), UserId = stylistUser.Id, SalonId = salon.Id, BranchId = branch.Id, Branch = branch, FullName = "Mona", FullNameAr = "منى", IsActive = true };
        var link = new StylistService { StylistId = stylist.Id, ServiceId = service.Id };
        stylist.StylistServices.Add(link);
        db.StylistServices.Add(link);
        db.Stylists.Add(stylist);
        db.WhatsAppConnections.Add(new WhatsAppConnection
        {
            Id = Guid.NewGuid(), SalonId = salon.Id, WabaId = "1", PhoneNumberId = "111", Status = ConnectionStatus.Connected,
            AssistantEnabled = true, EncryptedAccessToken = TokenCipher.Encrypt("token", key, salon.Id)
        });
        await db.SaveChangesAsync();
        (w.SalonId, w.OtherOwnerId, w._ownerId, w._serviceId, w._stylistId) = (salon.Id, other.Id, owner.Id, service.Id, stylist.Id);
        return w;
    }

    public static AiReply Call(string name, object args) =>
        new(null, new[] { new AiToolCall("c" + Interlocked.Increment(ref _n), name, JsonSerializer.Serialize(args)) });
    public AiReply Book(string time) => Call("CreateBooking", new { serviceId = _serviceId, staffId = _stylistId, date = Date, time });

    public static byte[] Hook(string user, string text, string? buttonId, string? wamid = null)
    {
        wamid ??= "wamid." + Guid.NewGuid().ToString("N");
        object message = buttonId == null
            ? new { id = wamid, from_user_id = user, type = "text", text = new { body = text } }
            : new { id = wamid, from_user_id = user, type = "interactive", interactive = new { button_reply = new { id = buttonId, title = text } } };
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            @object = "whatsapp_business_account",
            entry = new[] { new { changes = new[] { new { field = "messages", value = new
            {
                metadata = new { phone_number_id = "111" }, contacts = new[] { new { user_id = user } }, messages = new[] { message }
            } } } } }
        });
    }

    public WhatsAppWebhookController Webhook(byte[]? body, string? signature)
    {
        var http = new DefaultHttpContext();
        if (body != null) http.Request.Body = new MemoryStream(body);
        if (signature != null) http.Request.Headers["X-Hub-Signature-256"] = signature;
        return new WhatsAppWebhookController(_config, new WebhookIngest(Db()), NullLogger<WhatsAppWebhookController>.Instance)
        { ControllerContext = new ControllerContext { HttpContext = http } };
    }

    public async Task PostAsync(byte[] body)
    {
        var signature = "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(AppSecret), body)).ToLowerInvariant();
        Assert.IsType<OkResult>(await Webhook(body, signature).Receive(default));
    }

    public Task IngestAsync(string user, string text, string? buttonId = null) => PostAsync(Hook(user, text, buttonId));

    public Task ProcessOneAsync(Guid conversationId)
    {
        var db = Db();
        var bookings = new BookingService(db, new GenericRepository<StylistOffDay>(db), new Clock(), new BookingPolicy(_config));
        var sender = new MessageSender(db, Api, _config, NullLogger<MessageSender>.Instance);
        return new ConversationProcessor(db, bookings, new Clock(), Ai, sender, Moq.Mock.Of<INotificationService>(),
            NullLogger<ConversationProcessor>.Instance).ProcessAsync(conversationId, default);
    }

    public async Task ProcessAsync()
    {
        foreach (var id in await Db().WhatsAppConversations.AsNoTracking().Select(c => c.Id).ToListAsync())
            await ProcessOneAsync(id);
        await Task.Delay(20);
    }

    public async Task SayAsync(string user, string text, string? buttonId = null)
    {
        await IngestAsync(user, text, buttonId);
        await ProcessAsync();
    }

    public Task<int> CountBookingsAsync() => Db().Bookings.CountAsync(b => b.SalonId == SalonId);

    public OwnerWhatsAppController Owner(Guid? userId = null)
    {
        var db = Db();
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, (userId ?? _ownerId).ToString()) }, "test"));
        return new OwnerWhatsAppController(db, Api, Ai, new MessageSender(db, Api, _config, NullLogger<MessageSender>.Instance), _config)
        { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } } };
    }

    public async ValueTask DisposeAsync()
    {
        await TestDb.Context(_database).Database.EnsureDeletedAsync();
        foreach (var db in _contexts) await db.DisposeAsync();
    }

    private sealed class Clock : ISalonClock { public DateTime LocalNow => DateTime.UtcNow.AddHours(4); }
}

internal sealed class FakeAi : IAiChatClient
{
    public Queue<AiReply> Script { get; } = new();
    public Func<Task>? WhileThinking;
    public bool Fail;
    public int Calls;
    public IReadOnlyList<AiTurn>? LastTurns;
    public bool IsConfigured => true;

    public async Task<AiReply> CompleteAsync(string system, IReadOnlyList<AiTurn> turns, IReadOnlyList<AiToolSpec> tools, CancellationToken ct)
    {
        Calls++;
        LastTurns = turns.ToList();
        if (Fail) throw new HttpRequestException("down");
        if (WhileThinking is { } hook) { WhileThinking = null; await hook(); }
        return Script.Count > 0 ? Script.Dequeue() : new AiReply("How can I help?", Array.Empty<AiToolCall>());
    }
}

internal sealed class FakeApi : IWhatsAppApi
{
    public record Outbound(string? Phone, string Key, string Text, IReadOnlyList<ReplyButton>? Buttons);
    public List<Outbound> Sent { get; } = new();
    public Outbound Last => Sent[^1];

    public Task<string> SendAsync(string phoneNumberId, string token, string? phone, string contactKey, string text,
        IReadOnlyList<ReplyButton>? buttons, CancellationToken ct)
    {
        lock (Sent) { Sent.Add(new(phone, contactKey, text, buttons)); return Task.FromResult("wamid.out." + Guid.NewGuid().ToString("N")); }
    }
    public Task<string> ExchangeCodeAsync(string code, CancellationToken ct) => throw new NotSupportedException();
    public Task<IReadOnlyList<WhatsAppPhone>> GetPhoneNumbersAsync(string wabaId, string token, CancellationToken ct) => throw new NotSupportedException();
    public Task SubscribeAsync(string wabaId, string token, CancellationToken ct) => Task.CompletedTask;
    public Task UnsubscribeAsync(string wabaId, string token, CancellationToken ct) => Task.CompletedTask;
    public Task RegisterAsync(string phoneNumberId, string pin, string token, CancellationToken ct) => Task.CompletedTask;
}
