// ZAYNA.API/Controllers/NotificationController.cs
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.API.Controllers
{
    /// <summary>
    /// The signed-in user's own in-app notifications (customers and salon owners). Every query is filtered by the caller's
    /// user id, so nobody can read or change anyone else's notifications.
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/notifications")]
    public class NotificationController : ControllerBase
    {
        private const int MaxPageSize = 50;
        private readonly ApplicationDbContext _context;

        public NotificationController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetMine([FromQuery] int page = 1, [FromQuery] int pageSize = 10, [FromQuery] bool unreadOnly = false)
        {
            if (!TryGetUserId(out var userId)) return Unauthorized();

            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

            var mine = _context.Notifications.AsNoTracking().Where(n => n.UserId == userId);
            var query = unreadOnly ? mine.Where(n => !n.IsRead) : mine;

            var total = await query.CountAsync();
            var unread = await mine.CountAsync(n => !n.IsRead);

            var items = await query
                .OrderByDescending(n => n.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(n => new { n.Id, n.Title, n.TitleAr, n.Message, n.MessageAr, n.IsRead, n.CreatedAt, n.BookingId })
                .ToListAsync();

            return Ok(new { success = true, notifications = items, total, unread, page, pageSize });
        }

        /// <summary>Cheap count for the bell badge (polled by the navbar).</summary>
        [HttpGet("unread-count")]
        public async Task<IActionResult> UnreadCount()
        {
            if (!TryGetUserId(out var userId)) return Unauthorized();

            var count = await _context.Notifications.AsNoTracking().CountAsync(n => n.UserId == userId && !n.IsRead);
            return Ok(new { success = true, count });
        }

        [HttpPost("{id:guid}/read")]
        public async Task<IActionResult> MarkRead(Guid id)
        {
            if (!TryGetUserId(out var userId)) return Unauthorized();

            // Ownership is part of the lookup: someone else's notification simply "does not exist" for this caller.
            var notification = await _context.Notifications.FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId);
            if (notification == null)
                return NotFound(new { success = false, code = "NOTIFICATION_NOT_FOUND", message = "Notification not found." });

            if (!notification.IsRead)
            {
                notification.IsRead = true;
                await _context.SaveChangesAsync();
            }

            return Ok(new { success = true });
        }

        [HttpPost("read-all")]
        public async Task<IActionResult> MarkAllRead()
        {
            if (!TryGetUserId(out var userId)) return Unauthorized();

            var changed = await _context.Notifications
                .Where(n => n.UserId == userId && !n.IsRead)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));

            return Ok(new { success = true, changed });
        }

        private bool TryGetUserId(out Guid userId)
        {
            var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            return Guid.TryParse(value, out userId);
        }
    }
}
