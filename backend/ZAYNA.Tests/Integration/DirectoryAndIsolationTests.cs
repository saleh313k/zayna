using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;
using ZAYNA.Core.Entities;
using ZAYNA.Core.Enums;

namespace ZAYNA.Tests.Integration
{
    public class DirectoryAndIsolationTests
    {
        private static async Task<JsonElement> Listing(ApiHost api, Guid id) =>
            await ApiHost.Json(await api.Anonymous().GetAsync($"/api/publicsalons/{id}"));

        private static async Task<(Guid ClaimId, string Code, HttpClient Claimant, Guid UserId, string Email)> Claim(
            ApiHost api, Guid listing)
        {
            var (claimant, userId, email) = await api.UserAsync();
            var response = await claimant.PostAsJsonAsync($"/api/publicsalons/{listing}/claims",
                new { name = "Aisha", phone = "+968 9000 0000", businessName = "Aisha Beauty", city = "Seeb" });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var json = await ApiHost.Json(response);
            return (json.GetProperty("claimId").GetGuid(), json.GetProperty("verificationCode").GetString()!,
                claimant, userId, email);
        }

        private static async Task Expect(string code, HttpResponseMessage response)
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal(code, (await ApiHost.Json(response)).GetProperty("code").GetString());
        }

        [SqlServerFact]
        public async Task The_directory_reports_claimed_and_bookable_separately()
        {
            await using var api = await ApiHost.CreateAsync();
            var admin = await api.AdminAsync();
            var listing = await api.ListingAsync("Lotus");

            var before = await Listing(api, listing);
            Assert.False(before.GetProperty("isClaimed").GetBoolean());
            Assert.False(before.GetProperty("isActive").GetBoolean());
            Assert.Equal(JsonValueKind.Null, before.GetProperty("salonId").ValueKind);

            var claim = await Claim(api, listing);
            await admin.PostAsJsonAsync($"/api/admin/claims/{claim.ClaimId}/verify",
                new { method = "BusinessPhoneCall", code = claim.Code });
            var approved = await ApiHost.Json(
                await admin.PostAsJsonAsync($"/api/admin/claims/{claim.ClaimId}/approve", new { }));
            var salonId = approved.GetProperty("salonId").GetGuid();

            // Owned, but nothing to book yet.
            var claimed = await Listing(api, listing);
            Assert.True(claimed.GetProperty("isClaimed").GetBoolean());
            Assert.False(claimed.GetProperty("isActive").GetBoolean());
            Assert.Equal("Seeb", claimed.GetProperty("city").GetString());

            await using (var context = api.Database.NewContext())
            {
                var branch = await context.Branches.SingleAsync(b => b.SalonId == salonId);
                var service = new Service { SalonId = salonId, ServiceName = "Cut", DurationMinutes = 30, Price = 5m, IsActive = true };
                var stylist = new Stylist
                {
                    User = new User { FullName = "Stylist", Role = UserRole.Stylist },
                    SalonId = salonId, BranchId = branch.Id, FullName = "Stylist", FullNameAr = "مصفف", IsActive = true
                };
                stylist.StylistServices.Add(new StylistService { Service = service });
                context.Add(stylist);
                await context.SaveChangesAsync();
            }

            var active = await Listing(api, listing);
            Assert.True(active.GetProperty("isActive").GetBoolean());
            Assert.Equal(salonId, active.GetProperty("salonId").GetGuid());

            var inCity = await ApiHost.Json(await api.Anonymous().GetAsync("/api/publicsalons?city=seeb"));
            Assert.Equal(1, inCity.GetArrayLength());
            var elsewhere = await ApiHost.Json(await api.Anonymous().GetAsync("/api/publicsalons?city=Salalah"));
            Assert.Equal(0, elsewhere.GetArrayLength());
        }

        [SqlServerFact]
        public async Task A_phone_call_cannot_verify_a_listing_without_a_published_number()
        {
            await using var api = await ApiHost.CreateAsync();
            var admin = await api.AdminAsync();
            var listing = await api.ListingAsync();
            await using (var context = api.Database.NewContext())
                await context.PublicSalons.Where(p => p.Id == listing)
                    .ExecuteUpdateAsync(u => u.SetProperty(p => p.Phone, (string?)null));
            var claim = await Claim(api, listing);

            await Expect("LISTING_HAS_NO_PHONE", await admin.PostAsJsonAsync(
                $"/api/admin/claims/{claim.ClaimId}/verify", new { method = "BusinessPhoneCall", code = claim.Code }));
        }

        [SqlServerFact]
        public async Task A_verification_cannot_be_repeated_or_used_after_expiry()
        {
            await using var api = await ApiHost.CreateAsync();
            var admin = await api.AdminAsync();
            var claim = await Claim(api, await api.ListingAsync());
            var verify = $"/api/admin/claims/{claim.ClaimId}/verify";
            var body = new { method = "BusinessPhoneCall", code = claim.Code };

            Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync(verify, body)).StatusCode);
            await Expect("CLAIM_ALREADY_VERIFIED", await admin.PostAsJsonAsync(verify, body));

            await using (var context = api.Database.NewContext())
                await context.SalonClaims.Where(c => c.Id == claim.ClaimId)
                    .ExecuteUpdateAsync(u => u.SetProperty(c => c.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));

            await Expect("CLAIM_NOT_PENDING",
                await admin.PostAsJsonAsync($"/api/admin/claims/{claim.ClaimId}/approve", new { }));
        }

        [SqlServerFact]
        public async Task Registering_a_salon_while_being_approved_leaves_exactly_one_salon()
        {
            await using var api = await ApiHost.CreateAsync();
            var admin = await api.AdminAsync();

            for (var round = 0; round < 3; round++)
            {
                var claim = await Claim(api, await api.ListingAsync($"Race {round}"));
                await admin.PostAsJsonAsync($"/api/admin/claims/{claim.ClaimId}/verify",
                    new { method = "BusinessPhoneCall", code = claim.Code });

                var responses = await Task.WhenAll(
                    admin.PostAsJsonAsync($"/api/admin/claims/{claim.ClaimId}/approve", new { }),
                    claim.Claimant.PostAsJsonAsync("/api/auth/register-salon",
                        new { salonName = "Own", contactPhone = "+968 9111 1111", city = "Muscat", addressLine = "Street 1" }));

                Assert.Single(responses, r => r.IsSuccessStatusCode);
                Assert.All(responses, r => Assert.True((int)r.StatusCode < 500, $"{(int)r.StatusCode}"));
                await using var context = api.Database.NewContext();
                Assert.Equal(1, await context.Salons.CountAsync(s => s.UserId == claim.UserId));
            }
        }

        [SqlServerFact]
        public async Task A_salon_owner_cannot_read_or_change_another_salons_data()
        {
            await using var api = await ApiHost.CreateAsync();
            var a = await Scenario.SeedAsync(api.Database);
            var booking = await a.BookAsync(api.Database, 10);

            var (_, ownerBId, emailB) = await api.UserAsync(UserRole.Salon);
            await using (var context = api.Database.NewContext())
            {
                context.Salons.Add(new Salon { UserId = ownerBId, SalonName = "Other", IsVerified = true });
                await context.SaveChangesAsync();
            }
            var b = await api.SignInAsync(emailB);

            var attempts = new[]
            {
                await b.GetAsync($"/api/booking/{booking.Id}"),
                await b.GetAsync($"/api/booking/salon/{a.SalonId}"),
                await b.PutAsJsonAsync($"/api/booking/{booking.Id}/status", new { status = (int)BookingStatus.Cancelled }),
                await b.PostAsJsonAsync($"/api/booking/{booking.Id}/cancel", new { reason = "not mine" }),
                await b.PutAsJsonAsync($"/api/booking/{booking.Id}/reschedule",
                    new { bookingDate = a.Day.ToString("yyyy-MM-dd"), startTime = "14:00:00" }),
                await b.PutAsJsonAsync($"/api/owner/services/{a.ShortServiceId}",
                    new { name = "Hijacked", durationMinutes = 30, price = 0.1m }),
                await b.PostAsJsonAsync($"/api/owner/stylists/{a.StylistId}/off-days",
                    new { date = a.Day.ToString("yyyy-MM-dd") })
            };

            Assert.All(attempts, r => Assert.True(
                r.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound,
                $"{r.RequestMessage!.Method} {r.RequestMessage.RequestUri} answered {(int)r.StatusCode}"));

            await using var check = api.Database.NewContext();
            var unchanged = await check.Bookings.SingleAsync(x => x.Id == booking.Id);
            Assert.Equal(BookingStatus.Confirmed, unchanged.Status);
            Assert.Equal(new TimeSpan(10, 0, 0), unchanged.StartTime);
            Assert.Equal("Cut", (await check.Services.SingleAsync(s => s.Id == a.ShortServiceId)).ServiceName);
            Assert.False(await check.StylistOffDays.AnyAsync());
        }
    }
}
