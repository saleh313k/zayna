using ZAYNA.Core.Enums;
using ZAYNA.Core.WhatsApp;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.Infrastructure.WhatsApp;

/// <summary>Deleting stored chat data: by age (worker) and on request (salon owner).</summary>
public static class Retention
{
    /// <summary>WhatsApp:RetentionDays, default 90. At least 30: Meta redelivers for days and stats cover 30.</summary>
    public static int Days(IConfiguration config) =>
        int.TryParse(config["WhatsApp:RetentionDays"], out var d) ? Math.Max(30, d) : 90;

    /// <summary>Removes one batch of expired messages, then conversations that are old and empty.</summary>
    public static async Task<int> PurgeAsync(ApplicationDbContext db, DateTime cutoff, CancellationToken ct)
    {
        var messages = await db.WhatsAppMessages.Where(m => m.CreatedAt < cutoff).Take(500).ToListAsync(ct);
        db.WhatsAppMessages.RemoveRange(messages);
        await db.SaveChangesAsync(ct);
        var stale = await db.WhatsAppConversations
            .Where(c => c.LastMessageAt < cutoff && !db.WhatsAppMessages.Any(m => m.ConversationId == c.Id))
            .Take(100).ToListAsync(ct);
        foreach (var c in stale) await EraseAsync(db, c, ct);
        return messages.Count + stale.Count;
    }

    /// <summary>Deletes the conversation and anonymises its guest customer. Booking rows stay: they are the salon's records.</summary>
    public static async Task EraseAsync(ApplicationDbContext db, WhatsAppConversation conversation, CancellationToken ct)
    {
        if (conversation.CustomerId is { } customerId)
        {
            // Keep the name and phone note while an appointment is still ahead: the salon needs them to serve it.
            var today = DateTime.UtcNow.Date;
            var upcoming = await db.Bookings.AnyAsync(b => b.CustomerId == customerId && b.BookingDate >= today &&
                (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed), ct);
            if (!upcoming)
            {
                var customer = await db.Customers.Include(c => c.User).FirstOrDefaultAsync(c => c.Id == customerId, ct);
                if (customer != null)
                {
                    customer.FullName = "Deleted customer";
                    customer.User.FullName = "Deleted customer";
                }
                foreach (var booking in await db.Bookings.Where(b => b.CustomerId == customerId).ToListAsync(ct))
                    booking.Notes = null;
            }
        }
        db.WhatsAppMessages.RemoveRange(await db.WhatsAppMessages.Where(m => m.ConversationId == conversation.Id).ToListAsync(ct));
        db.WhatsAppConversations.Remove(conversation);
        await db.SaveChangesAsync(ct);
    }
}
