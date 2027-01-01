using Microsoft.EntityFrameworkCore;
using Xunit;
using ZAYNA.Core.Enums;

namespace ZAYNA.Tests.Integration
{
    public class LoyaltyConcurrencyTests
    {
        // Regression: completing two bookings of one customer at once used to lose one of the awards.
        [SqlServerFact]
        public async Task Simultaneous_completions_of_two_bookings_award_both()
        {
            await using var db = await TestDatabase.CreateAsync();
            var s = await Scenario.SeedAsync(db);
            var first = await s.BookAsync(db, 10);
            var second = await s.BookAsync(db, 11);
            s.Clock.LocalNow = s.Day.AddHours(13);

            await using var a = db.NewContext();
            await using var b = db.NewContext();
            // Both "requests" have the customer's old balance in memory before either one saves.
            await a.Customers.FirstAsync(c => c.Id == s.CustomerId);
            await b.Customers.FirstAsync(c => c.Id == s.CustomerId);

            await Task.WhenAll(
                s.Service(a).UpdateBookingStatusAsync(first.Id, BookingStatus.Completed),
                s.Service(b).UpdateBookingStatusAsync(second.Id, BookingStatus.Completed));

            await using var check = db.NewContext();
            Assert.Equal(20, (await check.Customers.FirstAsync(c => c.Id == s.CustomerId)).LoyaltyPointsBalance);
            Assert.Equal(2, await check.LoyaltyPointsHistory.CountAsync());
        }

        [SqlServerFact]
        public async Task Completing_one_booking_twice_awards_once()
        {
            await using var db = await TestDatabase.CreateAsync();
            var s = await Scenario.SeedAsync(db);
            var booking = await s.BookAsync(db, 10);
            s.Clock.LocalNow = s.Day.AddHours(13);

            var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
            {
                await using var context = db.NewContext();
                return await BookingConcurrencyTests.Attempt(
                    () => s.Service(context).UpdateBookingStatusAsync(booking.Id, BookingStatus.Completed));
            })));

            Assert.Single(results, accepted => accepted);
            await using var check = db.NewContext();
            Assert.Equal(10, (await check.Customers.FirstAsync(c => c.Id == s.CustomerId)).LoyaltyPointsBalance);
        }
    }
}
