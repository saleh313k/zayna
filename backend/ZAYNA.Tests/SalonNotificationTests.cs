using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using Zayna.Core.Interfaces;     // ISmsService, IEmailService
using ZAYNA.Core.Entities;
using ZAYNA.Core.Enums;
using ZAYNA.Core.Interfaces;     // IRepository<T> (note the upper-case ZAYNA namespace)
using ZAYNA.Infrastructure.Services;

namespace ZAYNA.Tests;

public class SalonNotificationTests
{
    private const string OwnerEmail = "owner@salon.example";
    private const string CustomerEmail = "aisha@customer.example";
    private const string CustomerPhone = "+96891234567";
    private const string CustomerNotes = "Please call me before the appointment";

    private readonly Mock<IRepository<Notification>> _notifications = new();
    private readonly Mock<ISmsService> _sms = new();
    private readonly Mock<IEmailService> _email = new();
    private readonly Mock<IRepository<User>> _users = new();
    private readonly List<(string To, string Subject, string Html)> _sent = new();
    private readonly Guid _ownerId = Guid.NewGuid();

    public SalonNotificationTests()
    {
        _email.Setup(e => e.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
              .Returns((string to, string subject, string html) =>
              {
                  _sent.Add((to, subject, html));
                  return Task.FromResult(true);
              });
    }

    private NotificationService Sut() =>
        new(_notifications.Object, _sms.Object, _email.Object, _users.Object, NullLogger<NotificationService>.Instance);

    private void OwnerExists(bool active = true, string? email = OwnerEmail, bool verified = true) =>
        _users.Setup(r => r.GetByIdAsync(_ownerId))
              .ReturnsAsync(new User { Id = _ownerId, IsActive = active, Email = email, IsEmailVerified = verified, FullName = "Salon Owner" });

    private Booking NewBooking(BookingStatus status = BookingStatus.Confirmed, string? notes = CustomerNotes, string customerName = "Aisha Al Balushi")
    {
        var user = new User { Id = Guid.NewGuid(), FullName = customerName, Email = CustomerEmail, PhoneNumber = CustomerPhone };
        return new Booking
        {
            Id = Guid.NewGuid(),
            BookingNumber = "ZB-2001",
            SalonId = Guid.NewGuid(),
            Salon = new Salon { UserId = _ownerId, SalonName = "Luxury Beauty Salon" },
            Customer = new Customer { UserId = user.Id, User = user, FullName = customerName },
            Service = new Service { ServiceName = "Haircut" },
            Stylist = new Stylist { FullName = "Ahmed", FullNameAr = "أحمد" },
            BookingDate = new DateTime(2030, 1, 5),
            StartTime = new TimeSpan(14, 30, 0),
            TotalPrice = 10.5m,
            Notes = notes,
            Status = status
        };
    }

    [Fact]
    public async Task New_booking_email_goes_to_the_salon_owner_with_the_customers_contact_details()
    {
        OwnerExists();
        await Sut().SendNewBookingToSalonAsync(NewBooking());

        var mail = Assert.Single(_sent);
        Assert.Equal(OwnerEmail, mail.To);
        Assert.Contains("ZB-2001", mail.Subject);
        Assert.Contains("Aisha Al Balushi", mail.Html);
        Assert.Contains(CustomerPhone, mail.Html);
        Assert.Contains(CustomerNotes, mail.Html);
        Assert.Contains("14:30", mail.Html);
    }

    [Fact]
    public async Task A_pending_booking_asks_the_owner_to_confirm_it()
    {
        OwnerExists();
        await Sut().SendNewBookingToSalonAsync(NewBooking(BookingStatus.Pending));
        Assert.Contains("Please confirm it", Assert.Single(_sent).Html);

        _sent.Clear();
        await Sut().SendNewBookingToSalonAsync(NewBooking(BookingStatus.Confirmed));
        Assert.DoesNotContain("Please confirm it", Assert.Single(_sent).Html);
    }

    [Fact]
    public async Task Customer_supplied_text_in_the_salon_email_is_html_encoded()
    {
        OwnerExists();
        await Sut().SendNewBookingToSalonAsync(NewBooking(notes: "<script>alert(1)</script>", customerName: "<b>Eve</b>"));

        var html = Assert.Single(_sent).Html;
        Assert.DoesNotContain("<script>", html);
        Assert.DoesNotContain("<b>Eve</b>", html);
        Assert.Contains("&lt;script&gt;", html);
    }

    [Theory]
    [InlineData(false, OwnerEmail)]   // owner account disabled
    [InlineData(true, null)]          // owner has no email
    [InlineData(true, "   ")]
    public async Task No_email_is_sent_when_the_owner_cannot_be_reached(bool active, string? email)
    {
        OwnerExists(active, email);
        await Sut().SendNewBookingToSalonAsync(NewBooking());   // must not throw
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task An_unverified_owner_address_never_receives_customer_details()
    {
        OwnerExists(verified: false);
        await Sut().SendNewBookingToSalonAsync(NewBooking());
        await Sut().SendBookingCancelledToSalonAsync(NewBooking());
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task The_owner_gets_an_in_app_notice_even_when_their_email_is_unverified()
    {
        OwnerExists(verified: false);
        var booking = NewBooking();
        await Sut().SendNewBookingToSalonAsync(booking);

        _notifications.Verify(r => r.AddAsync(It.Is<Notification>(n =>
            n.UserId == _ownerId &&
            n.BookingId == booking.Id &&
            n.Type == NotificationType.SalonNewBooking &&
            n.Message!.Contains("Aisha") &&
            n.Message.Contains("ZB-2001") &&
            !n.Message.Contains(CustomerPhone) &&          // the in-app text never carries the phone or notes
            !n.Message.Contains(CustomerNotes) &&
            !string.IsNullOrEmpty(n.MessageAr))), Times.Once);
        Assert.Empty(_sent);                                // ...and the email still waits for a verified address
    }

    [Fact]
    public async Task A_customer_cancellation_creates_its_own_kind_of_notice_for_the_owner()
    {
        OwnerExists();
        await Sut().SendBookingCancelledToSalonAsync(NewBooking());

        _notifications.Verify(r => r.AddAsync(It.Is<Notification>(n =>
            n.UserId == _ownerId && n.Type == NotificationType.SalonBookingCancelled && n.Message!.Contains("cancelled"))), Times.Once);
        Assert.Single(_sent);
    }

    [Fact]
    public async Task A_disabled_owner_gets_neither_notice_nor_email()
    {
        OwnerExists(active: false);
        await Sut().SendNewBookingToSalonAsync(NewBooking());

        _notifications.Verify(r => r.AddAsync(It.IsAny<Notification>()), Times.Never);
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task A_failing_database_write_never_stops_the_email()
    {
        OwnerExists();
        _notifications.Setup(r => r.AddAsync(It.IsAny<Notification>())).ThrowsAsync(new InvalidOperationException("DB down"));

        await Sut().SendNewBookingToSalonAsync(NewBooking());   // must not throw
        Assert.Single(_sent);
    }

    [Fact]
    public async Task A_missing_owner_record_is_tolerated()
    {
        _users.Setup(r => r.GetByIdAsync(_ownerId)).ReturnsAsync((User?)null);
        await Sut().SendNewBookingToSalonAsync(NewBooking());
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task A_failing_mail_server_never_breaks_the_booking()
    {
        OwnerExists();
        _email.Setup(e => e.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
              .ThrowsAsync(new InvalidOperationException("SMTP down"));

        await Sut().SendNewBookingToSalonAsync(NewBooking());          // swallowed and logged
        await Sut().SendBookingCancelledToSalonAsync(NewBooking());    // same for cancellations
    }

    [Fact]
    public async Task Cancellation_email_to_the_salon_includes_the_reason()
    {
        OwnerExists();
        var booking = NewBooking();
        booking.CancellationReason = "Feeling unwell";
        await Sut().SendBookingCancelledToSalonAsync(booking);

        var mail = Assert.Single(_sent);
        Assert.Equal(OwnerEmail, mail.To);
        Assert.Contains("Feeling unwell", mail.Html);
        Assert.Contains("ZB-2001", mail.Subject);
    }

    [Fact]
    public async Task The_customers_own_emails_never_contain_their_phone_or_notes()
    {
        OwnerExists();
        var booking = NewBooking();
        await Sut().SendBookingConfirmationAsync(booking);
        await Sut().SendBookingReminderAsync(booking);
        booking.CancellationReason = "Changed plans";
        await Sut().SendBookingCancellationAsync(booking);

        Assert.Equal(3, _sent.Count);
        Assert.All(_sent, mail =>
        {
            Assert.Equal(CustomerEmail, mail.To);
            Assert.DoesNotContain(CustomerPhone, mail.Html);
            Assert.DoesNotContain(CustomerNotes, mail.Html);
        });
    }
}
