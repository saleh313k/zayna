using ZAYNA.Core.Entities;

namespace ZAYNA.Core.Interfaces
{

    public interface INotificationService
    {
        Task SendBookingConfirmationAsync(Booking booking);
        Task SendBookingReminderAsync(Booking booking);
        Task SendBookingCancellationAsync(Booking booking);

        /// <summary>Tells the salon owner (by email) about a new booking. Best-effort: never throws.</summary>
        Task SendNewBookingToSalonAsync(Booking booking);

        /// <summary>Tells the salon owner (by email) that the CUSTOMER cancelled. Best-effort: never throws.</summary>
        Task SendBookingCancelledToSalonAsync(Booking booking);
        Task<IEnumerable<Notification>> GetUserNotificationsAsync(Guid userId);
        Task MarkAsReadAsync(Guid notificationId);
    }

}