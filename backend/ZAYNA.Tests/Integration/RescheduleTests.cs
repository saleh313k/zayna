using Microsoft.EntityFrameworkCore;
using Xunit;
using Zayna.Core.Exceptions;
using ZAYNA.Core.Entities;
using ZAYNA.Core.Enums;

namespace ZAYNA.Tests.Integration
{
    public class RescheduleTests
    {
        private static async Task<Booking?> MoveAsync(
            TestDatabase db, Scenario s, Guid bookingId, int hour, int minute = 0, bool byCustomer = true)
        {
            await using var context = db.NewContext();
            return await s.Service(context).RescheduleBookingAsync(bookingId, s.Day, new TimeSpan(hour, minute, 0), byCustomer);
        }

        [SqlServerFact]
        public async Task Moving_a_booking_frees_the_old_time_and_takes_the_new_one()
        {
            await using var db = await TestDatabase.CreateAsync();
            var s = await Scenario.SeedAsync(db);
            var booking = await s.BookAsync(db, 10);

            var moved = await MoveAsync(db, s, booking.Id, 14);

            Assert.Equal(new TimeSpan(14, 0, 0), moved!.StartTime);
            Assert.Equal(new TimeSpan(14, 30, 0), moved.EndTime);
            Assert.True(await BookingConcurrencyTests.Attempt(() => s.BookAsync(db, 10)));
            Assert.False(await BookingConcurrencyTests.Attempt(() => s.BookAsync(db, 14)));
        }

        [SqlServerFact]
        public async Task A_booking_can_move_into_time_that_overlaps_itself()
        {
            await using var db = await TestDatabase.CreateAsync();
            var s = await Scenario.SeedAsync(db);
            var booking = await s.BookAsync(db, 10, 0, longService: true);

            var moved = await MoveAsync(db, s, booking.Id, 10, 30);

            Assert.Equal(new TimeSpan(11, 30, 0), moved!.EndTime);
        }

        [SqlServerFact]
        public async Task A_taken_time_is_refused_and_the_booking_stays()
        {
            await using var db = await TestDatabase.CreateAsync();
            var s = await Scenario.SeedAsync(db);
            var booking = await s.BookAsync(db, 10);
            await s.BookAsync(db, 14);

            var error = await Assert.ThrowsAsync<AppException>(() => MoveAsync(db, s, booking.Id, 14));

            Assert.Equal("SLOT_UNAVAILABLE", error.Code);
            await using var check = db.NewContext();
            Assert.Equal(new TimeSpan(10, 0, 0), (await check.Bookings.FirstAsync(b => b.Id == booking.Id)).StartTime);
        }

        [SqlServerFact]
        public async Task Customers_must_give_notice_but_the_salon_need_not()
        {
            await using var db = await TestDatabase.CreateAsync();
            var s = await Scenario.SeedAsync(db);
            var booking = await s.BookAsync(db, 10);
            s.Clock.LocalNow = s.Day.AddHours(9).AddMinutes(30);

            var error = await Assert.ThrowsAsync<AppException>(() => MoveAsync(db, s, booking.Id, 16));
            Assert.Equal("RESCHEDULE_TOO_LATE", error.Code);

            Assert.NotNull(await MoveAsync(db, s, booking.Id, 16, byCustomer: false));
        }

        [SqlServerFact]
        public async Task A_cancelled_booking_cannot_be_moved()
        {
            await using var db = await TestDatabase.CreateAsync();
            var s = await Scenario.SeedAsync(db);
            var booking = await s.BookAsync(db, 10);
            await using (var context = db.NewContext())
                await s.Service(context).CancelBookingAsync(booking.Id, null);

            var error = await Assert.ThrowsAsync<AppException>(() => MoveAsync(db, s, booking.Id, 14));

            Assert.Equal("BOOKING_NOT_RESCHEDULABLE", error.Code);
        }

        [SqlServerFact]
        public async Task A_move_and_a_new_booking_cannot_both_take_the_same_time()
        {
            await using var db = await TestDatabase.CreateAsync();
            var s = await Scenario.SeedAsync(db);
            var booking = await s.BookAsync(db, 10);

            var results = await Task.WhenAll(
                Task.Run(() => BookingConcurrencyTests.Attempt(() => MoveAsync(db, s, booking.Id, 14))),
                Task.Run(() => BookingConcurrencyTests.Attempt(() => s.BookAsync(db, 14))));

            Assert.Single(results, accepted => accepted);
        }

        [SqlServerFact]
        public async Task A_stale_move_cannot_revive_a_cancelled_booking()
        {
            await using var db = await TestDatabase.CreateAsync();
            var s = await Scenario.SeedAsync(db);
            var booking = await s.BookAsync(db, 10);

            await using var staleContext = db.NewContext();
            await staleContext.Bookings.FirstAsync(b => b.Id == booking.Id);
            await using (var other = db.NewContext())
                await s.Service(other).CancelBookingAsync(booking.Id, null);

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
                s.Service(staleContext).RescheduleBookingAsync(booking.Id, s.Day, new TimeSpan(14, 0, 0), true));

            await using var check = db.NewContext();
            Assert.Equal(BookingStatus.Cancelled, (await check.Bookings.FirstAsync(b => b.Id == booking.Id)).Status);
        }
    }
}
