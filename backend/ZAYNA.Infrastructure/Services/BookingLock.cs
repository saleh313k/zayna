using Microsoft.Data.SqlClient;
using Zayna.Core.Exceptions;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.Infrastructure.Services
{
    /// <summary>
    /// SQL Server application lock that serialises everything which changes a stylist's calendar for one day
    /// (new bookings, rescheduling, days off). Must be called inside a transaction; released on commit/rollback.
    /// </summary>
    public static class BookingLock
    {
        private const int LockFailedNumber = 51000;

        public static Task AcquireAsync(ApplicationDbContext context, Guid stylistId, DateTime date) =>
            AcquireAsync(context, $"zayna:booking:{stylistId:N}:{date:yyyyMMdd}",
                new AppException("BOOKING_BUSY",
                    "This stylist is being booked by other customers right now. Please try again in a moment.", 503));

        /// <summary>The same lock for another named resource; <paramref name="busy"/> is thrown after 10 seconds.</summary>
        public static async Task AcquireAsync(ApplicationDbContext context, string resource, AppException busy)
        {
            try
            {
                await context.Database.ExecuteSqlInterpolatedAsync($@"
                    DECLARE @r int;
                    EXEC @r = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
                    IF @r < 0 THROW 51000, 'Could not acquire the lock.', 1;");
            }
            catch (SqlException ex) when (ex.Number == LockFailedNumber)
            {
                throw busy;
            }
        }
    }
}
