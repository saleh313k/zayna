using Microsoft.EntityFrameworkCore;
using Xunit;
using Zayna.API.Controllers;
using Zayna.Core.Exceptions;
using ZAYNA.Core.Enums;

namespace ZAYNA.Tests.Integration
{
    public class BookingConcurrencyTests
    {
        /// <summary>Runs an action and returns whether it was accepted; only the expected refusals count as "no".</summary>
        internal static async Task<bool> Attempt(Func<Task> action)
        {
            try { await action(); return true; }
            catch (AppException ex) when (ex.StatusCode == 409) { return false; }
            catch (DbUpdateConcurrencyException) { return false; }
        }

        [SqlServerFact]
        public async Task Only_one_of_many_simultaneous_requests_gets_a_slot()
        {
            await using var db = await TestDatabase.CreateAsync();
            var s = await Scenario.SeedAsync(db);

            var results = await Task.WhenAll(Enumerable.Range(0, 8)
                .Select(_ => Task.Run(() => Attempt(() => s.BookAsync(db, 10)))));

            Assert.Single(results, accepted => accepted);
            await using var check = db.NewContext();
            Assert.Equal(1, await check.Bookings.CountAsync());
        }

        [SqlServerFact]
        public async Task Overlapping_bookings_with_different_start_times_cannot_both_win()
        {
            await using var db = await TestDatabase.CreateAsync();
            var s = await Scenario.SeedAsync(db);

            var results = await Task.WhenAll(
                Task.Run(() => Attempt(() => s.BookAsync(db, 10, 0, longService: true))),
                Task.Run(() => Attempt(() => s.BookAsync(db, 10, 30))));

            Assert.Single(results, accepted => accepted);
        }

        [SqlServerFact]
        public async Task A_cancelled_slot_can_be_booked_again()
        {
            await using var db = await TestDatabase.CreateAsync();
            var s = await Scenario.SeedAsync(db);
            var first = await s.BookAsync(db, 10);

            await using (var context = db.NewContext())
                Assert.True(await s.Service(context).CancelBookingAsync(first.Id, "changed plans"));

            Assert.True(await Attempt(() => s.BookAsync(db, 10)));
        }

        [SqlServerFact]
        public async Task A_stale_cancel_cannot_overwrite_a_completed_booking()
        {
            await using var db = await TestDatabase.CreateAsync();
            var s = await Scenario.SeedAsync(db);
            var booking = await s.BookAsync(db, 10);
            s.Clock.LocalNow = s.Day.AddHours(11);

            await using var staleContext = db.NewContext();
            await staleContext.Bookings.FirstAsync(b => b.Id == booking.Id); // read while still Confirmed

            await using (var other = db.NewContext())
                await s.Service(other).UpdateBookingStatusAsync(booking.Id, BookingStatus.Completed);

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
                () => s.Service(staleContext).CancelBookingAsync(booking.Id, "too late"));

            await using var check = db.NewContext();
            Assert.Equal(BookingStatus.Completed, (await check.Bookings.FirstAsync(b => b.Id == booking.Id)).Status);
        }

        [SqlServerFact]
        public async Task A_day_off_and_a_booking_for_that_day_cannot_both_be_accepted()
        {
            await using var db = await TestDatabase.CreateAsync();
            var s = await Scenario.SeedAsync(db);

            for (var i = 0; i < 5; i++)
            {
                var day = s.Day.AddDays(i);
                var booking = s.NewBooking(10);
                booking.BookingDate = day;

                await Task.WhenAll(
                    Task.Run(async () =>
                    {
                        await using var context = db.NewContext();
                        await Attempt(() => s.Service(context).CreateBookingAsync(booking));
                    }),
                    Task.Run(async () =>
                    {
                        await using var context = db.NewContext();
                        await s.Owner(context).AddOffDay(s.StylistId, new OffDayRequest(DateOnly.FromDateTime(day), null));
                    }));

                await using var check = db.NewContext();
                var booked = await check.Bookings.AnyAsync(b => b.BookingDate == day);
                var off = await check.StylistOffDays.AnyAsync(o => o.OffDate == day);
                Assert.True(booked ^ off, $"Day {day:yyyy-MM-dd}: booked={booked}, day off={off}");
            }
        }
    }
}
