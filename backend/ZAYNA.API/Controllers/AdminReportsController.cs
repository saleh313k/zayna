// ZAYNA.API/Controllers/AdminReportsController.cs
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text;
using ZAYNA.Core.Enums;
using ZAYNA.Infrastructure.Data;
using ZAYNA.Infrastructure.Services;

namespace ZAYNA.API.Controllers
{
    /// <summary>
    /// Admin reports built from real data. Dates are the salons' local booking dates (inclusive). Revenue means the total
    /// price of COMPLETED bookings; payment is made at the salon, so this is expected revenue, not money processed by ZAYNA.
    /// The CSV deliberately has no customer name, phone or email.
    /// </summary>
    [Authorize(Roles = "Admin")]
    [ApiController]
    [Route("api/admin/reports")]
    public class AdminReportsController : ControllerBase
    {
        private const int MaxCsvRows = 50_000;
        private readonly ApplicationDbContext _context;

        public AdminReportsController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet("summary")]
        public async Task<IActionResult> Summary([FromQuery] DateTime? from, [FromQuery] DateTime? to)
        {
            var (start, end) = ReportRange.Resolve(from, to, DateTime.UtcNow);
            var bookings = _context.Bookings.AsNoTracking().Where(b => b.BookingDate >= start && b.BookingDate <= end);

            var statusRows = await bookings.GroupBy(b => b.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync();
            var byStatus = Enum.GetValues<BookingStatus>()
                .Select(s => new { status = s.ToString(), count = statusRows.FirstOrDefault(x => x.Status == s)?.Count ?? 0 })
                .ToList();

            var completed = bookings.Where(b => b.Status == BookingStatus.Completed);
            var revenue = await completed.SumAsync(b => (decimal?)b.TotalPrice) ?? 0m;

            var salonRows = await completed.GroupBy(b => b.SalonId)
                .Select(g => new { SalonId = g.Key, Bookings = g.Count(), Revenue = g.Sum(b => b.TotalPrice) })
                .OrderByDescending(x => x.Revenue).ThenByDescending(x => x.Bookings)
                .Take(5).ToListAsync();
            var salonIds = salonRows.Select(x => x.SalonId).ToList();
            var salonNames = await _context.Salons.AsNoTracking().Where(s => salonIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.SalonName);

            var serviceRows = await completed.GroupBy(b => b.ServiceId)
                .Select(g => new { ServiceId = g.Key, Bookings = g.Count(), Revenue = g.Sum(b => b.TotalPrice) })
                .OrderByDescending(x => x.Bookings).ThenByDescending(x => x.Revenue)
                .Take(5).ToListAsync();
            var serviceIds = serviceRows.Select(x => x.ServiceId).ToList();
            var serviceNames = await _context.Services.AsNoTracking().Where(s => serviceIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.ServiceName);

            var daily = await bookings.GroupBy(b => b.BookingDate)
                .Select(g => new { Date = g.Key, Bookings = g.Count(), Completed = g.Count(b => b.Status == BookingStatus.Completed) })
                .OrderBy(x => x.Date).ToListAsync();

            var endExclusive = end.AddDays(1);
            var newCustomers = await _context.Users.CountAsync(u => u.Role == UserRole.Customer && u.CreatedAt >= start && u.CreatedAt < endExclusive);
            var newSalons = await _context.Salons.CountAsync(s => s.CreatedAt >= start && s.CreatedAt < endExclusive);

            return Ok(new
            {
                success = true,
                from = start,
                to = end,
                totalBookings = byStatus.Sum(x => x.count),
                completedRevenue = revenue,
                newCustomers,
                newSalons,
                byStatus,
                topSalons = salonRows.Select(x => new { salonId = x.SalonId, name = salonNames.GetValueOrDefault(x.SalonId), x.Bookings, x.Revenue }),
                topServices = serviceRows.Select(x => new { serviceId = x.ServiceId, name = serviceNames.GetValueOrDefault(x.ServiceId), x.Bookings, x.Revenue }),
                daily
            });
        }

        [HttpGet("bookings.csv")]
        public async Task<IActionResult> BookingsCsv([FromQuery] DateTime? from, [FromQuery] DateTime? to)
        {
            var (start, end) = ReportRange.Resolve(from, to, DateTime.UtcNow);

            var rows = await _context.Bookings.AsNoTracking()
                .Where(b => b.BookingDate >= start && b.BookingDate <= end)
                .OrderBy(b => b.BookingDate).ThenBy(b => b.StartTime)
                .Take(MaxCsvRows + 1)
                .Select(b => new
                {
                    b.BookingNumber,
                    b.BookingDate,
                    b.StartTime,
                    b.Status,
                    Salon = b.Salon.SalonName,
                    Service = b.Service.ServiceName,
                    Stylist = b.Stylist.FullName,
                    b.TotalPrice,
                    b.CreatedAt
                })
                .ToListAsync();

            var truncated = rows.Count > MaxCsvRows;
            if (truncated) rows.RemoveAt(rows.Count - 1);

            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder("BookingNumber,Date,StartTime,Status,Salon,Service,Stylist,TotalOMR,CreatedAtUtc\r\n");
            foreach (var r in rows)
            {
                sb.Append(CsvField.Escape(r.BookingNumber)).Append(',')
                  .Append(r.BookingDate.ToString("yyyy-MM-dd", inv)).Append(',')
                  .Append(r.StartTime.ToString(@"hh\:mm", inv)).Append(',')
                  .Append(r.Status).Append(',')
                  .Append(CsvField.Escape(r.Salon)).Append(',')
                  .Append(CsvField.Escape(r.Service)).Append(',')
                  .Append(CsvField.Escape(r.Stylist)).Append(',')
                  .Append(r.TotalPrice.ToString("0.000", inv)).Append(',')
                  .Append(r.CreatedAt.ToString("yyyy-MM-dd HH:mm", inv)).Append("\r\n");
            }

            // UTF-8 with BOM so Excel shows Arabic names correctly.
            var bytes = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
            if (truncated) Response.Headers["X-Report-Truncated"] = "true";
            return File(bytes, "text/csv; charset=utf-8", $"zayna-bookings-{start:yyyyMMdd}-{end:yyyyMMdd}.csv");
        }
    }
}
