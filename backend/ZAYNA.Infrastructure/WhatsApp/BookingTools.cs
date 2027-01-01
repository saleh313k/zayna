using System.Globalization;
using System.Text.Json;
using Zayna.Core.Interfaces;
using ZAYNA.Core.Enums;
using ZAYNA.Core.Interfaces;
using ZAYNA.Core.WhatsApp;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.Infrastructure.WhatsApp;

/// <summary>A change awaiting the customer's confirmation. Stored on the conversation.</summary>
public record PendingAction(string Id, string Kind, Guid ServiceId, Guid StylistId, DateTime Start, Guid? BookingId,
    decimal Price, DateTime CreatedAt, DateTime ExpiresAt);

public record ToolOutcome(string Result, PendingAction? Pending = null, string? Summary = null, bool Handoff = false);

/// <summary>
/// Everything the model can do. The salon and customer come from the conversation, never from model arguments,
/// so no prompt can reach another salon's or another customer's data.
/// </summary>
public class BookingTools
{
    public const int MaxUpcomingPerContact = 5;

    private readonly ApplicationDbContext _db;
    private readonly IBookingService _bookings;
    private readonly ISalonClock _clock;
    private readonly WhatsAppConnection _connection;
    private readonly WhatsAppConversation _conversation;

    public BookingTools(ApplicationDbContext db, IBookingService bookings, ISalonClock clock,
        WhatsAppConnection connection, WhatsAppConversation conversation)
    {
        _db = db; _bookings = bookings; _clock = clock; _connection = connection; _conversation = conversation;
    }

    private Guid SalonId => _conversation.SalonId;

    private static AiToolSpec Spec(string name, string description, string properties = "", string required = "") => new(name, description,
        $"{{\"type\":\"object\",\"properties\":{{{properties}}},\"required\":[{required}]}}");

    private const string Sid = "\"serviceId\":{\"type\":\"string\"}";
    private const string Stf = "\"staffId\":{\"type\":\"string\"}";
    private const string Day = "\"date\":{\"type\":\"string\",\"description\":\"yyyy-MM-dd\"}";
    private const string Time = "\"time\":{\"type\":\"string\",\"description\":\"HH:mm, 24h\"}";
    private const string Bid = "\"bookingId\":{\"type\":\"string\"}";

    public IReadOnlyList<AiToolSpec> Specs()
    {
        var specs = new List<AiToolSpec>
        {
            Spec("GetSalonInformation", "Salon name, description, branches, addresses, phones and working hours."),
            Spec("GetSalonServices", "Active services with prices (OMR) and durations."),
            Spec("GetServiceDetails", "One service and the staff who perform it.", Sid, "\"serviceId\""),
            Spec("GetStaffList", "Staff members and their branches."),
            Spec("GetAvailableSlots", "Real free start times for a service on a date.", $"{Sid},{Day},{Stf}", "\"serviceId\",\"date\""),
            Spec("GetCustomerBookings", "This customer's upcoming bookings at this salon."),
            Spec("TransferToHuman", "Hand the conversation to salon staff.")
        };
        const string note = " This does NOT perform it: the system sends the customer a confirmation request.";
        if (_connection.AllowBooking)
            specs.Add(Spec("CreateBooking", "Prepare a booking." + note, $"{Sid},{Stf},{Day},{Time}", "\"serviceId\",\"staffId\",\"date\",\"time\""));
        if (_connection.AllowCancel)
            specs.Add(Spec("CancelBooking", "Prepare a cancellation." + note, Bid, "\"bookingId\""));
        if (_connection.AllowReschedule)
            specs.Add(Spec("GetRescheduleSlots", "Free start times for moving one of this customer's bookings.", $"{Bid},{Day}", "\"bookingId\",\"date\""));
        if (_connection.AllowReschedule)
            specs.Add(Spec("RescheduleBooking", "Prepare moving a booking (same service and staff)." + note, $"{Bid},{Day},{Time}", "\"bookingId\",\"date\",\"time\""));
        return specs;
    }

    public async Task<ToolOutcome> ExecuteAsync(AiToolCall call)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(call.ArgumentsJson) ? "{}" : call.ArgumentsJson);
            var a = doc.RootElement;
            // Flags are re-checked here: a model can name a tool it was not offered.
            return call.Name switch
            {
                "GetSalonInformation" => await InfoAsync(),
                "GetSalonServices" => await ServicesAsync(),
                "GetServiceDetails" => await ServiceAsync(Guid.Parse(Arg(a, "serviceId"))),
                "GetStaffList" => await StaffAsync(),
                "GetAvailableSlots" => await SlotsAsync(Guid.Parse(Arg(a, "serviceId")), Date(a), Opt(a, "staffId")),
                "GetCustomerBookings" => await CustomerBookingsAsync(),
                "TransferToHuman" => new ToolOutcome("Transferred.", Handoff: true),
                "GetRescheduleSlots" when _connection.AllowReschedule => await RescheduleSlotsAsync(Guid.Parse(Arg(a, "bookingId")), Date(a)),
                "CreateBooking" when _connection.AllowBooking => await PrepareCreateAsync(
                    Guid.Parse(Arg(a, "serviceId")), Guid.Parse(Arg(a, "staffId")), Date(a) + Clock(a)),
                "CancelBooking" when _connection.AllowCancel => await PrepareChangeAsync("cancel", Guid.Parse(Arg(a, "bookingId")), null),
                "RescheduleBooking" when _connection.AllowReschedule => await PrepareChangeAsync("reschedule", Guid.Parse(Arg(a, "bookingId")), Date(a) + Clock(a)),
                _ => Error("That tool is not available.")
            };
        }
        catch (Exception ex) when (ex is JsonException or FormatException or KeyNotFoundException or InvalidOperationException)
        {
            return Error("Invalid arguments. Use ids returned by the other tools, dates as yyyy-MM-dd and times as HH:mm.");
        }
    }

    private static string Arg(JsonElement a, string name) => a.GetProperty(name).GetString() ?? throw new FormatException();
    private static Guid? Opt(JsonElement a, string name) =>
        a.TryGetProperty(name, out var v) && Guid.TryParse(v.GetString(), out var g) ? g : null;
    private static DateTime Date(JsonElement a) => DateTime.ParseExact(Arg(a, "date"), "yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static TimeSpan Clock(JsonElement a) => TimeSpan.ParseExact(Arg(a, "time"), @"hh\:mm", CultureInfo.InvariantCulture);
    private static ToolOutcome Json(object value) => new(JsonSerializer.Serialize(value,
        new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    private static ToolOutcome Error(string message) => Json(new { error = message });

    private async Task<ToolOutcome> InfoAsync()
    {
        var salon = await _db.Salons.AsNoTracking().FirstAsync(s => s.Id == SalonId);
        var branches = await _db.Branches.AsNoTracking().Include(b => b.WorkingHours)
            .Where(b => b.SalonId == SalonId && b.IsActive).ToListAsync();
        return Json(new
        {
            salon.SalonName, salon.SalonNameAr, salon.AboutText, salon.AboutTextAr, salon.ContactPhone,
            acceptingBookings = salon.IsVerified,
            additionalInformation = _connection.BusinessInfo,
            branches = branches.Select(b => new
            {
                b.BranchName, b.BranchNameAr, b.AddressLine, b.City, b.PhoneNumber,
                hours = b.WorkingHours.OrderBy(h => (int)h.DayOfWeek).Select(h =>
                    h.IsClosed ? $"{h.DayOfWeek}: closed" : $"{h.DayOfWeek}: {h.OpenTime:hh\\:mm}-{h.CloseTime:hh\\:mm}")
            })
        });
    }

    private async Task<ToolOutcome> ServicesAsync()
    {
        var services = await _db.Services.AsNoTracking().Where(s => s.SalonId == SalonId && s.IsActive).ToListAsync();
        return Json(services.Select(s => new { id = s.Id, s.ServiceName, s.ServiceNameAr, s.Category, priceOmr = s.Price, s.DurationMinutes }));
    }

    private async Task<List<Stylist>> ActiveStaffAsync(Guid? serviceId)
    {
        var staff = await _db.Stylists.AsNoTracking().Include(s => s.Branch).Include(s => s.StylistServices)
            .Where(s => s.SalonId == SalonId && s.IsActive).ToListAsync();
        return staff.Where(s => s.Branch is { IsActive: true } &&
            (serviceId == null || s.StylistServices.Any(x => x.ServiceId == serviceId))).ToList();
    }

    private static object StaffView(Stylist s) =>
        new { id = s.Id, s.FullName, s.FullNameAr, branch = s.Branch?.BranchName, branchAr = s.Branch?.BranchNameAr };

    private async Task<ToolOutcome> StaffAsync() => Json((await ActiveStaffAsync(null)).Select(StaffView));

    private Task<Service?> FindServiceAsync(Guid id) =>
        _db.Services.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id && s.SalonId == SalonId && s.IsActive);

    private async Task<ToolOutcome> ServiceAsync(Guid id)
    {
        var s = await FindServiceAsync(id);
        if (s == null) return Error("Service not found.");
        return Json(new
        {
            id = s.Id, s.ServiceName, s.ServiceNameAr, s.Description, s.DescriptionAr, priceOmr = s.Price, s.DurationMinutes,
            staff = (await ActiveStaffAsync(id)).Select(StaffView)
        });
    }

    private async Task<ToolOutcome> SlotsAsync(Guid serviceId, DateTime date, Guid? staffId)
    {
        if (await FindServiceAsync(serviceId) == null) return Error("Service not found.");
        var result = new List<object>();
        foreach (var s in (await ActiveStaffAsync(serviceId)).Where(s => staffId == null || s.Id == staffId).Take(20))
        {
            var slots = (await _bookings.GetAvailableTimeSlotsAsync(s.Id, serviceId, date)).Select(t => t.ToString(@"hh\:mm")).ToList();
            if (slots.Count > 0) result.Add(new { staffId = s.Id, s.FullName, s.FullNameAr, branch = s.Branch!.BranchName, times = slots });
        }
        return Json(new { date = date.ToString("yyyy-MM-dd"), available = result });
    }

    private async Task<ToolOutcome> RescheduleSlotsAsync(Guid bookingId, DateTime date)
    {
        // Ownership first: the engine itself does not know who is asking.
        if ((await UpcomingAsync()).All(b => b.Id != bookingId)) return Error("No such upcoming booking for this customer.");
        var slots = await _bookings.GetRescheduleSlotsAsync(bookingId, date);
        return Json(new { date = date.ToString("yyyy-MM-dd"), times = slots.Select(t => t.ToString(@"hh\:mm")) });
    }

    /// <summary>This contact's live, not-yet-started bookings at THIS salon.</summary>
    private async Task<List<Booking>> UpcomingAsync()
    {
        if (_conversation.CustomerId is not { } customerId) return new();
        var now = _clock.LocalNow;
        var all = await _bookings.GetCustomerBookingsAsync(customerId);
        return all.Where(b => b.SalonId == SalonId && b.BookingDate.Date + b.StartTime > now &&
            (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed)).ToList();
    }

    private async Task<ToolOutcome> CustomerBookingsAsync() => Json((await UpcomingAsync()).Select(b => new
    {
        bookingId = b.Id, b.BookingNumber, date = b.BookingDate.ToString("yyyy-MM-dd"), time = b.StartTime.ToString(@"hh\:mm"),
        service = b.Service?.ServiceName, staff = b.Stylist?.FullName, status = b.Status.ToString()
    }));

    private async Task<ToolOutcome> PrepareCreateAsync(Guid serviceId, Guid stylistId, DateTime start)
    {
        var service = await FindServiceAsync(serviceId);
        var stylist = (await ActiveStaffAsync(serviceId)).FirstOrDefault(s => s.Id == stylistId);
        if (service == null || stylist == null) return Error("That service and staff member combination does not exist here.");
        if ((await UpcomingAsync()).Count >= MaxUpcomingPerContact) return Error("This customer has too many upcoming bookings. Offer a human.");
        var slots = await _bookings.GetAvailableTimeSlotsAsync(stylistId, serviceId, start.Date);
        if (!slots.Contains(start.TimeOfDay)) return Error("That time is not available. Call GetAvailableSlots.");
        return Prepared("create", service, stylist, start, null);
    }

    private async Task<ToolOutcome> PrepareChangeAsync(string kind, Guid bookingId, DateTime? newStart)
    {
        var booking = (await UpcomingAsync()).FirstOrDefault(b => b.Id == bookingId);
        if (booking == null) return Error("No such upcoming booking for this customer.");
        var service = await _db.Services.AsNoTracking().FirstAsync(s => s.Id == booking.ServiceId && s.SalonId == SalonId);
        var stylist = await _db.Stylists.AsNoTracking().Include(s => s.Branch).FirstAsync(s => s.Id == booking.StylistId && s.SalonId == SalonId);
        if (newStart is { } start && !(await _bookings.GetRescheduleSlotsAsync(bookingId, start.Date)).Contains(start.TimeOfDay))
            return Error("That time is not available. Call GetRescheduleSlots.");
        return Prepared(kind, service, stylist, newStart ?? booking.BookingDate.Date + booking.StartTime, bookingId, booking.TotalPrice);
    }

    private ToolOutcome Prepared(string kind, Service service, Stylist stylist, DateTime start, Guid? bookingId, decimal? price = null)
    {
        var now = DateTime.UtcNow;
        var pending = new PendingAction(Guid.NewGuid().ToString("N")[..12], kind, service.Id, stylist.Id, start, bookingId,
            price ?? service.Price, now, now.AddMinutes(15));
        return new ToolOutcome("Confirmation requested.", pending, Summary(_conversation.Language, pending, service, stylist));
    }

    public static string Summary(string lang, PendingAction p, Service service, Stylist stylist) => Texts.Summary(lang, p.Kind,
        Name(lang, service.ServiceName, service.ServiceNameAr), Name(lang, stylist.FullName, stylist.FullNameAr),
        Name(lang, stylist.Branch?.BranchName, stylist.Branch?.BranchNameAr), p.Start, p.Price);

    public static string Name(string lang, string? en, string? ar) =>
        (lang == "ar" && !string.IsNullOrWhiteSpace(ar) ? ar : en) ?? ar ?? "";
}
