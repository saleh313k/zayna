// ============================================
// ZAYNA.Infrastructure/Data/ApplicationDbContext.cs
// ============================================
using Core.Entities;
using Microsoft.EntityFrameworkCore;
using ZAYNA.Core.Entities;
using ZAYNA.Core.WhatsApp;

namespace ZAYNA.Infrastructure.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users { get; set; }
    public DbSet<Customer> Customers { get; set; }
    public DbSet<Salon> Salons { get; set; }
    public DbSet<Branch> Branches { get; set; }
    public DbSet<Stylist> Stylists { get; set; }
    public DbSet<Service> Services { get; set; }
    public DbSet<Booking> Bookings { get; set; }
    public DbSet<Payment> Payments { get; set; }
    public DbSet<StylistService> StylistServices { get; set; }
    public DbSet<BranchWorkingHours> BranchWorkingHours { get; set; }
    public DbSet<LoyaltyPointsHistory> LoyaltyPointsHistory { get; set; }
    public DbSet<Notification> Notifications { get; set; }
    public DbSet<Review> Reviews { get; set; }
    public DbSet<StylistOffDay> StylistOffDays { get; set; }
    public DbSet<OTPVerification> OTPVerifications { get; set; }
    public DbSet<SocialAuthProvider> SocialAuthProviders { get; set; }
    public DbSet<EmailOutboxMessage> EmailOutbox { get; set; }
    public DbSet<SalonClaim> SalonClaims { get; set; }
    public DbSet<SalonClaimAudit> SalonClaimAudits { get; set; }
    public DbSet<PublicSalon> PublicSalons => Set<PublicSalon>();
    public DbSet<WhatsAppConnection> WhatsAppConnections => Set<WhatsAppConnection>();
    public DbSet<WhatsAppConversation> WhatsAppConversations => Set<WhatsAppConversation>();
    public DbSet<WhatsAppMessage> WhatsAppMessages => Set<WhatsAppMessage>();


    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        ZAYNA.Infrastructure.WhatsApp.WhatsAppModel.Configure(modelBuilder);

        // User
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            // PhoneNumber and Email are both optional (Google users have no phone; OTP users may have no email)
            // but unique when present. EF/SQL Server emit a filtered unique index (WHERE col IS NOT NULL).
            entity.HasIndex(e => e.PhoneNumber).IsUnique();
            entity.HasIndex(e => e.Email).IsUnique();
            entity.Property(e => e.FullName).HasMaxLength(100).IsRequired();
            entity.Property(e => e.PhoneNumber).HasMaxLength(20);
            entity.Property(e => e.Email).HasMaxLength(256);
        });

        // Customer
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User)
                .WithOne(u => u.Customer)
                .HasForeignKey<Customer>(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Salon
        modelBuilder.Entity<Salon>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Rating).HasColumnType("decimal(18,2)");
            entity.HasOne(e => e.User)
                .WithOne(u => u.Salon)
                .HasForeignKey<Salon>(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Branch
        modelBuilder.Entity<Branch>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Salon)
                .WithMany(s => s.Branches)
                .HasForeignKey(e => e.SalonId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // BranchWorkingHours
        modelBuilder.Entity<BranchWorkingHours>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Branch)
                .WithMany(b => b.WorkingHours)
                .HasForeignKey(e => e.BranchId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Stylist
        modelBuilder.Entity<Stylist>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User)
                .WithOne(u => u.Stylist)
                .HasForeignKey<Stylist>(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            
            entity.HasOne(e => e.Salon)
                .WithMany(s => s.Stylists)
                .HasForeignKey(e => e.SalonId)
                .OnDelete(DeleteBehavior.Restrict);
            
            // WithMany(b => b.Stylists): the relationship was previously declared as WithMany(), so EF created a second,
            // always-NULL foreign key (shadow column Stylist.BranchId1) for the Branch.Stylists collection.
            entity.HasOne(e => e.Branch)
                .WithMany(b => b.Stylists)
                .HasForeignKey(e => e.BranchId)
                .OnDelete(DeleteBehavior.SetNull);

            // Same column type EF already used by default (decimal(18,2)); stated explicitly to silence the model warning.
            entity.Property(e => e.Rating).HasColumnType("decimal(18,2)");
        });

        // Service
        modelBuilder.Entity<Service>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Salon)
                .WithMany(s => s.Services)
                .HasForeignKey(e => e.SalonId)
                .OnDelete(DeleteBehavior.Cascade);
            
            entity.Property(e => e.Price).HasColumnType("decimal(18,3)"); // OMR has 3 decimal places
        });

        // StylistService (Many-to-Many)
        modelBuilder.Entity<StylistService>(entity =>
        {
            entity.HasKey(e => new { e.StylistId, e.ServiceId });
            
            entity.HasOne(e => e.Stylist)
                .WithMany(s => s.StylistServices)
                .HasForeignKey(e => e.StylistId)
                .OnDelete(DeleteBehavior.Cascade);
            
            entity.HasOne(e => e.Service)
                .WithMany(s => s.StylistServices)
                .HasForeignKey(e => e.ServiceId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Booking
        modelBuilder.Entity<Booking>(entity =>
        {
            entity.HasKey(e => e.Id);
            
            entity.HasOne(e => e.Customer)
                .WithMany(c => c.Bookings)
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
            
            entity.HasOne(e => e.Salon)
                .WithMany()
                .HasForeignKey(e => e.SalonId)
                .OnDelete(DeleteBehavior.Restrict);
            
            entity.HasOne(e => e.Branch)
                .WithMany(b => b.Bookings)
                .HasForeignKey(e => e.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            
            entity.HasOne(e => e.Stylist)
                .WithMany(s => s.Bookings)
                .HasForeignKey(e => e.StylistId)
                .OnDelete(DeleteBehavior.Restrict);
            
            entity.HasOne(e => e.Service)
                .WithMany(s => s.Bookings)
                .HasForeignKey(e => e.ServiceId)
                .OnDelete(DeleteBehavior.Restrict);
            
            entity.Property(e => e.TotalPrice).HasColumnType("decimal(18,3)");

            // Two requests changing the same booking at once (cancel vs complete, double "Completed") must not both
            // succeed: the UPDATE only applies while the status is still the one that was read. No schema change.
            entity.Property(e => e.Status).IsConcurrencyToken();
            // Also guards changes that keep the status (rescheduling). Every booking change sets UpdatedAt.
            entity.Property(e => e.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(e => e.BookingDate);

            // Plain index on the foreign key, stated explicitly. Without it EF treats the composite index below as covering
            // StylistId and drops this one, but that composite index is FILTERED (Status <> Cancelled), so it cannot serve
            // queries that include cancelled bookings. `dotnet ef migrations add Check` revealed the difference.
            entity.HasIndex(e => e.StylistId);

            // TotalAmount is only a convenience wrapper over TotalPrice. Persisting it created a second, 2-decimal
            // column whose value could overwrite the exact TotalPrice when a booking was read back.
            entity.Ignore(e => e.TotalAmount);

            // Booking numbers are unique when present (older rows may have none).
            entity.HasIndex(e => e.BookingNumber).IsUnique();

            // Database-level backstop against double booking: one live booking per stylist, date and start time.
            // (Status 4 = Cancelled, which frees the slot.) Overlaps of different lengths are prevented by the
            // per-stylist lock in BookingService; this index guarantees it even if that lock were ever bypassed.
            entity.HasIndex(e => new { e.StylistId, e.BookingDate, e.StartTime })
                  .IsUnique()
                  .HasFilter("[Status] <> 4");
        });

        // Payment
        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Booking)
                .WithOne(b => b.Payment)
                .HasForeignKey<Payment>(e => e.BookingId)
                .OnDelete(DeleteBehavior.Cascade);
            
            entity.Property(e => e.Amount).HasColumnType("decimal(18,3)");
        });

        // Notification
        modelBuilder.Entity<Notification>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Booking)
                .WithMany(b => b.Notifications)
                .HasForeignKey(e => e.BookingId)
                .OnDelete(DeleteBehavior.Cascade);

            // "My notifications, newest first" and the unread badge are the hot queries.
            // NOTE: this is a model change: generate the migration with `dotnet ef migrations add NotificationUserIndex`.
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
        });

        // EmailOutbox
        modelBuilder.Entity<EmailOutboxMessage>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ToEmail).HasMaxLength(256).IsRequired();
            entity.Property(e => e.Subject).HasMaxLength(500).IsRequired();
            entity.Property(e => e.HtmlBody).IsRequired();
            entity.Property(e => e.DedupeKey).HasMaxLength(64).IsRequired();
            entity.HasIndex(e => e.DedupeKey).IsUnique();
            entity.HasIndex(e => new { e.Status, e.NextAttemptAt });
        });

        // Salon claims: the database guarantees one salon per listing and one open claim per listing and per user.
        modelBuilder.Entity<Salon>(entity =>
        {
            entity.HasIndex(e => e.PublicSalonId).IsUnique().HasFilter("[PublicSalonId] IS NOT NULL");
            entity.HasOne<PublicSalon>().WithMany().HasForeignKey(e => e.PublicSalonId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SalonClaim>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ClaimantName).HasMaxLength(100).IsRequired();
            entity.Property(e => e.ClaimantPhone).HasMaxLength(30).IsRequired();
            entity.Property(e => e.BusinessName).HasMaxLength(200).IsRequired();
            entity.Property(e => e.City).HasMaxLength(100);
            entity.Property(e => e.Note).HasMaxLength(1000);
            entity.Property(e => e.VerificationCodeHash).HasMaxLength(64).IsRequired();
            entity.Property(e => e.DecisionReason).HasMaxLength(500);
            entity.Property(e => e.RowVersion).IsRowVersion();
            entity.HasIndex(e => e.PublicSalonId).IsUnique().HasFilter("[Status] = 0");
            entity.HasIndex(e => e.ClaimantUserId).IsUnique().HasFilter("[Status] = 0");
            entity.HasOne<PublicSalon>().WithMany().HasForeignKey(e => e.PublicSalonId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.ClaimantUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SalonClaimAudit>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Action).HasMaxLength(40).IsRequired();
            entity.Property(e => e.Details).HasMaxLength(1000);
            entity.HasIndex(e => e.ClaimId);
            entity.HasOne<SalonClaim>().WithMany().HasForeignKey(e => e.ClaimId).OnDelete(DeleteBehavior.Restrict);
        });

        // Review
        modelBuilder.Entity<Review>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Customer)
                .WithMany(c => c.Reviews)
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
            
            entity.HasOne(e => e.Salon)
                .WithMany(s => s.Reviews)
                .HasForeignKey(e => e.SalonId)
                .OnDelete(DeleteBehavior.Restrict);
            
            entity.HasOne(e => e.Booking)
                .WithMany()
                .HasForeignKey(e => e.BookingId)
                .OnDelete(DeleteBehavior.SetNull);

            // One review per booking, enforced by the database (the controller check alone is racy).
            entity.HasIndex(e => e.BookingId).IsUnique();
        });

        // LoyaltyPointsHistory
        modelBuilder.Entity<LoyaltyPointsHistory>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Customer)
                .WithMany(c => c.LoyaltyPointsHistory)
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // StylistOffDay
        modelBuilder.Entity<StylistOffDay>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Stylist)
                .WithMany(s => s.OffDays)
                .HasForeignKey(e => e.StylistId)
                .OnDelete(DeleteBehavior.Cascade);
            
            entity.HasIndex(e => new { e.StylistId, e.OffDate });
        });

        // OTPVerification
        modelBuilder.Entity<OTPVerification>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.PhoneNumber, e.Code });
        });

        // SocialAuthProvider
        modelBuilder.Entity<SocialAuthProvider>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User)
                .WithMany(u => u.SocialAuthProviders)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            
            entity.HasIndex(e => new { e.Provider, e.ProviderUserId }).IsUnique();
        });
    }
}