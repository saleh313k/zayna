using Zayna.Core.Interfaces;
using ZAYNA.Core.Enums;
namespace ZAYNA.Infrastructure.Services
{
    public class NotificationService : INotificationService
    {
        private readonly IRepository<Notification> _notificationRepository;
        private readonly ISmsService _smsService;
        private readonly IEmailService _emailService;
        private readonly IRepository<User> _userRepository;
        private readonly ILogger<NotificationService> _logger;

        public NotificationService(
            IRepository<Notification> notificationRepository,
            ISmsService smsService,
            IEmailService emailService,
            IRepository<User> userRepository,
            ILogger<NotificationService> logger)
        {
            _notificationRepository = notificationRepository;
            _smsService = smsService;
            _emailService = emailService;
            _userRepository = userRepository;
            _logger = logger;
        }

        // The salon owner is the user who owns the salon (Salon.UserId).
        //   * The IN-APP notice is always created for an active owner: only that signed-in owner can ever read it.
        //   * The EMAIL carries the CUSTOMER's name, phone and notes, so it goes only to a VERIFIED owner address
        //     (a mistyped, unverified address would leak them to a stranger).
        // Every step is best-effort: a booking must never fail because a notification could not be delivered.
        private async Task NotifySalonOwnerAsync(
            Booking booking, NotificationType type,
            string title, string titleAr, string message, string messageAr,
            EmailTemplates.EmailContent email, string what)
        {
            User? owner;
            try
            {
                var salon = booking.Salon;
                owner = salon == null || salon.UserId == Guid.Empty ? null : await _userRepository.GetByIdAsync(salon.UserId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not load the salon owner for booking {BookingId}: {What} notice not sent.", booking.Id, what);
                return;
            }

            if (owner == null || !owner.IsActive)
            {
                _logger.LogWarning("No active owner for the salon of booking {BookingId}: {What} notice not sent.", booking.Id, what);
                return;
            }

            try
            {
                await _notificationRepository.AddAsync(new Notification
                {
                    BookingId = booking.Id,
                    UserId = owner.Id,
                    Title = title,
                    TitleAr = titleAr,
                    Message = message,
                    MessageAr = messageAr,
                    Type = type
                });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "The in-app {What} notice for booking {BookingId} failed.", what, booking.Id);
            }

            if (!owner.IsEmailVerified || string.IsNullOrWhiteSpace(owner.Email))
            {
                _logger.LogWarning("The owner of booking {BookingId} has no verified email: {What} email not sent.", booking.Id, what);
                return;
            }

            try
            {
                var sent = await _emailService.SendEmailAsync(owner.Email, email.Subject, email.Html);
                if (!sent)
                    _logger.LogWarning("The {What} email for booking {BookingId} was not sent.", what, booking.Id);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "The {What} email for booking {BookingId} failed.", what, booking.Id);
            }
        }

        public Task SendNewBookingToSalonAsync(Booking booking)
        {
            var m = BookingEmailModel.FromBooking(booking);
            var when = $"{booking.BookingDate:dd/MM/yyyy} {booking.StartTime.ToString(@"hh\:mm")}";
            var customer = string.IsNullOrWhiteSpace(m.CustomerName) ? "A customer" : m.CustomerName!.Trim();
            var customerAr = string.IsNullOrWhiteSpace(m.CustomerName) ? "عميل" : m.CustomerName!.Trim();
            return NotifySalonOwnerAsync(booking, NotificationType.SalonNewBooking,
                "New booking", "حجز جديد",
                $"{customer} booked {m.ServiceName} on {when} (#{m.BookingNumber})" + (m.NeedsConfirmation ? ". Please confirm it." : "."),
                $"حجز {customerAr} خدمة {(string.IsNullOrWhiteSpace(m.ServiceNameAr) ? m.ServiceName : m.ServiceNameAr)} بتاريخ {when} (#{m.BookingNumber})" + (m.NeedsConfirmation ? ". يرجى تأكيده." : "."),
                EmailTemplates.NewBookingForSalon(m), "new-booking");
        }

        public Task SendBookingCancelledToSalonAsync(Booking booking)
        {
            var m = BookingEmailModel.FromBooking(booking);
            var when = $"{booking.BookingDate:dd/MM/yyyy} {booking.StartTime.ToString(@"hh\:mm")}";
            var customer = string.IsNullOrWhiteSpace(m.CustomerName) ? "The customer" : m.CustomerName!.Trim();
            var customerAr = string.IsNullOrWhiteSpace(m.CustomerName) ? "العميل" : m.CustomerName!.Trim();
            return NotifySalonOwnerAsync(booking, NotificationType.SalonBookingCancelled,
                "Booking cancelled by the customer", "ألغى العميل الحجز",
                $"{customer} cancelled booking #{m.BookingNumber} ({when}). The time is free again.",
                $"ألغى {customerAr} الحجز #{m.BookingNumber} ({when}). أصبح الوقت متاحاً من جديد.",
                EmailTemplates.BookingCancelledForSalon(m), "cancellation");
        }

        // SMS is an optional channel: skipped when the customer has no phone number (Google / email sign-ups).
        // The provider returns false when it is not configured, so a missing provider never breaks a booking.
        private async Task TrySendSmsAsync(Booking booking, string message)
        {
            var phone = booking.Customer?.User?.PhoneNumber;
            if (string.IsNullOrWhiteSpace(phone)) return;
            try
            {
                await _smsService.SendAsync(phone, message);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "SMS for booking {BookingId} failed.", booking.Id);
            }
        }

        // Email is best-effort too: no address (e.g. phone-only sign-up) means skip; a failure is logged, never thrown.
        private async Task TrySendEmailAsync(Booking booking, EmailTemplates.EmailContent content)
        {
            var to = booking.Customer?.User?.Email;
            if (string.IsNullOrWhiteSpace(to)) return;
            try
            {
                var sent = await _emailService.SendEmailAsync(to, content.Subject, content.Html);
                if (!sent)
                    _logger.LogWarning("Email for booking {BookingId} was not sent.", booking.Id);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Email for booking {BookingId} failed.", booking.Id);
            }
        }

        public async Task SendBookingConfirmationAsync(Booking booking)
        {
            var notification = new Notification
            {
                BookingId = booking.Id,
                UserId = booking.Customer.UserId,
                Title = "Booking Confirmed",
                TitleAr = "تم تأكيد الحجز",
                Message = $"Your booking #{booking.BookingNumber} has been confirmed for {booking.BookingDate:dd/MM/yyyy} at {booking.StartTime.ToString(@"hh\:mm")}",
                MessageAr = $"تم تأكيد حجزك #{booking.BookingNumber} بتاريخ {booking.BookingDate:dd/MM/yyyy} في الساعة {booking.StartTime.ToString(@"hh\:mm")}",
                Type = NotificationType.BookingConfirmation
            };

            await _notificationRepository.AddAsync(notification);

            await TrySendSmsAsync(booking, notification.Message);
            await TrySendEmailAsync(booking, EmailTemplates.BookingConfirmed(BookingEmailModel.FromBooking(booking)));
        }

        public async Task SendBookingReminderAsync(Booking booking)
        {
            var salonName = booking.Salon?.SalonName ?? "your salon";
            var salonNameAr = booking.Salon?.SalonNameAr ?? salonName;
            var time = booking.StartTime.ToString(@"hh\:mm");

            var notification = new Notification
            {
                BookingId = booking.Id,
                UserId = booking.Customer.UserId,
                Title = "Booking Reminder",
                TitleAr = "تذكير بالحجز",
                Message = $"Reminder: your appointment at {salonName} is at {time} on {booking.BookingDate:dd/MM/yyyy}",
                MessageAr = $"تذكير: موعدك في {salonNameAr} الساعة {time} بتاريخ {booking.BookingDate:dd/MM/yyyy}",
                Type = NotificationType.BookingReminder
            };

            // Saved first: this record is what stops the scheduler from reminding the same booking twice.
            await _notificationRepository.AddAsync(notification);

            await TrySendSmsAsync(booking, notification.Message);
            await TrySendEmailAsync(booking, EmailTemplates.BookingReminder(BookingEmailModel.FromBooking(booking)));
        }

        public async Task SendBookingCancellationAsync(Booking booking)
        {
            var notification = new Notification
            {
                BookingId = booking.Id,
                UserId = booking.Customer.UserId,
                Title = "Booking Cancelled",
                TitleAr = "تم إلغاء الحجز",
                Message = $"Your booking #{booking.BookingNumber} has been cancelled.",
                MessageAr = $"تم إلغاء حجزك #{booking.BookingNumber}",
                Type = NotificationType.BookingCancellation
            };

            await _notificationRepository.AddAsync(notification);

            await TrySendSmsAsync(booking, notification.Message);
            await TrySendEmailAsync(booking, EmailTemplates.BookingCancelled(BookingEmailModel.FromBooking(booking)));
        }

        public async Task SendBookingRescheduledAsync(Booking booking, DateTime previousStart, bool byCustomer)
        {
            var model = BookingEmailModel.FromBooking(booking);
            var when = $"{booking.BookingDate:dd/MM/yyyy} {booking.StartTime.ToString(@"hh\:mm")}";
            var before = previousStart.ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);

            var notification = new Notification
            {
                BookingId = booking.Id,
                UserId = booking.Customer.UserId,
                Title = "Booking Rescheduled",
                TitleAr = "تم تغيير موعد الحجز",
                Message = $"Your booking #{booking.BookingNumber} moved from {before} to {when}.",
                MessageAr = $"تم نقل حجزك #{booking.BookingNumber} من {before} إلى {when}",
                Type = NotificationType.BookingRescheduled
            };
            await _notificationRepository.AddAsync(notification);

            await TrySendSmsAsync(booking, notification.Message);
            await TrySendEmailAsync(booking, EmailTemplates.BookingRescheduled(model, previousStart));

            if (byCustomer)
                await NotifySalonOwnerAsync(booking, NotificationType.BookingRescheduled,
                    "Booking moved by the customer", "نقل العميل موعد الحجز",
                    $"Booking #{booking.BookingNumber} moved from {before} to {when}." + (model.NeedsConfirmation ? " Please confirm it." : ""),
                    $"تم نقل الحجز #{booking.BookingNumber} من {before} إلى {when}" + (model.NeedsConfirmation ? ". يرجى تأكيده." : ""),
                    EmailTemplates.BookingRescheduledForSalon(model, previousStart), "reschedule");
        }

        public async Task SendClaimDecisionAsync(Guid userId, string salonName, bool approved, string? reason)
        {
            await _notificationRepository.AddAsync(new Notification
            {
                UserId = userId,
                Title = approved ? "Salon claim approved" : "Salon claim rejected",
                TitleAr = approved ? "تمت الموافقة على طلب ملكية الصالون" : "تم رفض طلب ملكية الصالون",
                Message = approved ? $"You are now the owner of {salonName} on ZAYNA." : $"Your claim for {salonName} was rejected. {reason}".Trim(),
                MessageAr = approved ? $"أصبحت الآن مالك {salonName} على زينة." : $"تم رفض طلبك لملكية {salonName}. {reason}".Trim(),
                Type = NotificationType.SalonClaimDecision
            });

            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null || !user.IsActive || !user.IsEmailVerified || string.IsNullOrWhiteSpace(user.Email)) return;

            var email = EmailTemplates.ClaimDecision(user.FullName, salonName, approved, reason);
            if (!await _emailService.SendEmailAsync(user.Email, email.Subject, email.Html))
                _logger.LogWarning("The claim decision email for user {UserId} was not sent.", userId);
        }

        public async Task<IEnumerable<Notification>> GetUserNotificationsAsync(Guid userId)
        {
            return await _notificationRepository.FindAsync(n => n.UserId == userId);
        }

        public async Task MarkAsReadAsync(Guid notificationId)
        {
            var notification = await _notificationRepository.GetByIdAsync(notificationId);
            if (notification != null)
            {
                notification.IsRead = true;
                await _notificationRepository.UpdateAsync(notification);
            }
        }
    }
}
