using ZAYNA.Core.WhatsApp;

namespace ZAYNA.Infrastructure.WhatsApp;

public static class WhatsAppModel
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WhatsAppConnection>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.WabaId).HasMaxLength(40);
            e.Property(x => x.PhoneNumberId).HasMaxLength(40);
            e.Property(x => x.DisplayPhoneNumber).HasMaxLength(40);
            e.Property(x => x.VerifiedName).HasMaxLength(200);
            e.Property(x => x.Language).HasMaxLength(5);
            e.Property(x => x.CustomInstructions).HasMaxLength(2000);
            e.Property(x => x.BusinessInfo).HasMaxLength(4000);
            e.HasIndex(x => x.SalonId).IsUnique();
            // One salon per connected number.
            e.HasIndex(x => x.PhoneNumberId).IsUnique().HasFilter("[Status] = 1");
            e.HasOne<Salon>().WithMany().HasForeignKey(x => x.SalonId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<WhatsAppConversation>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.ContactKey).HasMaxLength(150);
            e.Property(x => x.PhoneNumber).HasMaxLength(20);
            e.Property(x => x.ContactName).HasMaxLength(200);
            e.Property(x => x.Language).HasMaxLength(5);
            e.HasIndex(x => new { x.SalonId, x.ContactKey }).IsUnique();
            e.HasIndex(x => new { x.SalonId, x.LastMessageAt });
            e.HasOne<Salon>().WithMany().HasForeignKey(x => x.SalonId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<WhatsAppMessage>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.WamId).HasMaxLength(200);
            e.Property(x => x.Type).HasMaxLength(30);
            e.Property(x => x.ReplyId).HasMaxLength(256);
            e.Property(x => x.Error).HasMaxLength(500);
            e.Property(x => x.BookingEvent).HasMaxLength(20);
            e.HasIndex(x => x.WamId).IsUnique();
            e.HasIndex(x => new { x.ConversationId, x.CreatedAt });
            e.HasIndex(x => new { x.SalonId, x.CreatedAt });
            e.HasIndex(x => new { x.ProcessedAt, x.Author });
            e.HasOne<WhatsAppConversation>().WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
