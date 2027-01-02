using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;
using ZAYNA.Core.Entities;
using ZAYNA.Core.Enums;

namespace ZAYNA.Tests.Integration
{
    public class BookingPhoneVisibilityTests
    {
        private const string Phone = "+968 9222 2222";

        private sealed record Setup(ApiHost Api, TestClock Clock, Scenario Salon, Guid BookingId, HttpClient Customer)
            : IAsyncDisposable
        {
            public ValueTask DisposeAsync() => Api.DisposeAsync();
        }

        /// <summary>A booking at 10:00-10:30, three days after "now", owned by the signed-in customer.</summary>
        private static async Task<Setup> SetUpAsync(bool published)
        {
            var clock = new TestClock();
            var api = await ApiHost.CreateAsync(clock);
            var s = await Scenario.SeedAsync(api.Database);
            var booking = await s.BookAsync(api.Database, 10);

            Guid customerUserId;
            await using (var context = api.Database.NewContext())
            {
                await context.Salons.Where(x => x.Id == s.SalonId).ExecuteUpdateAsync(u => u
                    .SetProperty(x => x.ContactPhone, Phone)
                    .SetProperty(x => x.ShowPhonePublicly, published));
                customerUserId = (await context.Customers.SingleAsync(c => c.Id == s.CustomerId)).UserId;
            }

            return new Setup(api, clock, s, booking.Id, await api.SignInAsSeededAsync(customerUserId));
        }

        private static async Task SetStatusAsync(Setup t, BookingStatus status)
        {
            await using var context = t.Api.Database.NewContext();
            await context.Bookings.Where(b => b.Id == t.BookingId)
                .ExecuteUpdateAsync(u => u.SetProperty(b => b.Status, status));
        }

        private static async Task<JsonElement> Get(HttpClient client, string url)
        {
            var response = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await ApiHost.Json(response);
        }

        private static string? PhoneOf(JsonElement booking) => booking.GetProperty("salon").GetProperty("phone").GetString();

        /// <summary>The number as the client sees it: on the single booking and in "my bookings", which must agree.</summary>
        private static async Task<string?> CustomerSees(Setup t)
        {
            var one = PhoneOf((await Get(t.Customer, $"/api/booking/{t.BookingId}")).GetProperty("booking"));
            var list = (await Get(t.Customer, "/api/booking/my-bookings")).GetProperty("bookings");
            Assert.Equal(one, PhoneOf(list[0]));
            return one;
        }

        [SqlServerTheory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task The_owner_of_an_active_booking_sees_the_phone(bool published)
        {
            await using var t = await SetUpAsync(published);

            foreach (var status in new[] { BookingStatus.Pending, BookingStatus.InProgress, BookingStatus.Confirmed })
            {
                await SetStatusAsync(t, status);
                Assert.Equal(Phone, await CustomerSees(t));
            }

            var moved = await t.Customer.PutAsJsonAsync($"/api/booking/{t.BookingId}/reschedule",
                new { bookingDate = t.Salon.Day.ToString("yyyy-MM-dd"), startTime = "14:00:00" });
            Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
            Assert.Equal(Phone, PhoneOf((await ApiHost.Json(moved)).GetProperty("booking")));

            // The public profile follows only the switch, booking or no booking.
            var options = await Get(t.Api.Anonymous(), $"/api/catalog/salons/{t.Salon.SalonId}/booking-options");
            Assert.Equal(published ? Phone : null, options.GetProperty("salon").GetProperty("phone").GetString());
        }

        [SqlServerTheory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task A_cancelled_booking_hides_the_phone(bool published)
        {
            await using var t = await SetUpAsync(published);

            var cancelled = await t.Customer.PostAsJsonAsync($"/api/booking/{t.BookingId}/cancel", new { reason = "plans" });

            Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
            Assert.Null(await CustomerSees(t));
        }

        [SqlServerTheory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Completed_missed_and_past_bookings_hide_the_phone(bool published)
        {
            await using var t = await SetUpAsync(published);

            foreach (var status in new[] { BookingStatus.Completed, BookingStatus.NoShow })
            {
                await SetStatusAsync(t, status);
                Assert.Null(await CustomerSees(t));
            }

            // Still "Confirmed" because nobody closed it: the time decides.
            await SetStatusAsync(t, BookingStatus.Confirmed);
            t.Clock.LocalNow = t.Salon.Day.AddHours(10).AddMinutes(29);
            Assert.Equal(Phone, await CustomerSees(t));
            t.Clock.LocalNow = t.Salon.Day.AddHours(10).AddMinutes(30);
            Assert.Null(await CustomerSees(t));
        }

        [SqlServerTheory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Another_customer_gets_nothing(bool published)
        {
            await using var t = await SetUpAsync(published);
            var (other, _, _) = await t.Api.UserAsync();
            var url = $"/api/booking/{t.BookingId}";

            var direct = await other.GetAsync(url);
            var list = await Get(other, "/api/booking/my-bookings");

            Assert.Equal(HttpStatusCode.NotFound, direct.StatusCode);
            Assert.DoesNotContain("9222 2222", await direct.Content.ReadAsStringAsync());
            Assert.Equal(0, list.GetProperty("bookings").GetArrayLength());
            Assert.Equal(HttpStatusCode.Unauthorized, (await t.Api.Anonymous().GetAsync(url)).StatusCode);
        }

        [SqlServerTheory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task The_salon_owner_and_admin_keep_the_phone_but_other_salons_see_nothing(bool published)
        {
            await using var t = await SetUpAsync(published);
            await SetStatusAsync(t, BookingStatus.Cancelled);
            var owner = await t.Api.SignInAsSeededAsync(t.Salon.SalonUserId);
            var admin = await t.Api.AdminAsync();
            var (otherOwner, otherOwnerId, _) = await t.Api.UserAsync(UserRole.Salon);
            await using (var context = t.Api.Database.NewContext())
            {
                context.Salons.Add(new Salon { UserId = otherOwnerId, SalonName = "Other", IsVerified = true });
                await context.SaveChangesAsync();
            }
            var url = $"/api/booking/{t.BookingId}";

            Assert.Equal(Phone, PhoneOf((await Get(owner, url)).GetProperty("booking")));
            Assert.Equal(Phone, PhoneOf((await Get(admin, url)).GetProperty("booking")));
            Assert.Equal(HttpStatusCode.NotFound, (await otherOwner.GetAsync(url)).StatusCode);
        }
    }
}
