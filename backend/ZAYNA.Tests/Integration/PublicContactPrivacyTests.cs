using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;
using ZAYNA.Core.Enums;

namespace ZAYNA.Tests.Integration
{
    public class PublicContactPrivacyTests
    {
        private const string Phone = "+968 9222 2222";
        private const string Email = "private.owner@example.test";

        /// <summary>A bookable salon, claimed from a listing, that has not consented to anything.</summary>
        private static async Task<(ApiHost Api, Scenario Salon, Guid Listing)> SetUpAsync()
        {
            var api = await ApiHost.CreateAsync();
            var s = await Scenario.SeedAsync(api.Database);
            var listing = await api.ListingAsync("Private Salon");

            await using var context = api.Database.NewContext();
            await context.Salons.Where(x => x.Id == s.SalonId).ExecuteUpdateAsync(u => u
                .SetProperty(x => x.PublicSalonId, (Guid?)listing)
                .SetProperty(x => x.ContactPhone, Phone)
                .SetProperty(x => x.ContactEmail, Email));
            await context.Services.Where(x => x.Id == s.ShortServiceId)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Category, "Hair"));
            await context.Services.Where(x => x.Id == s.LongServiceId)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Category, "Hair "));
            return (api, s, listing);
        }

        private static async Task<JsonElement> Get(HttpClient client, string url)
        {
            var response = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await ApiHost.Json(response);
        }

        private static object Profile(bool? showPhone = null, string? whatsApp = null, bool? confirm = null) => new
        {
            name = "Test Salon", phone = Phone, email = Email,
            showPhonePublicly = showPhone, whatsAppNumber = whatsApp, confirmWhatsAppNumber = confirm
        };

        /// <summary>Every anonymous endpoint that returns a salon.</summary>
        private static async Task<string> EverythingPublic(ApiHost api, Scenario s, Guid listing)
        {
            var client = api.Anonymous();
            var urls = new[]
            {
                "/api/publicSalons", $"/api/publicSalons/{listing}",
                "/api/catalog/salons", $"/api/catalog/salons/{s.SalonId}/booking-options",
                "/api/salon", $"/api/salon/{s.SalonId}"
            };
            var all = "";
            foreach (var url in urls) all += (await Get(client, url)).GetRawText();
            return all;
        }

        private static void IsNull(JsonElement record, string field) =>
            Assert.Equal(JsonValueKind.Null, record.GetProperty(field).ValueKind);

        [SqlServerFact]
        public async Task An_imported_listing_shows_no_number_and_invents_nothing()
        {
            await using var api = await ApiHost.CreateAsync();
            var listing = await api.ListingAsync(); // imported with a phone number

            var one = await Get(api.Anonymous(), $"/api/publicSalons/{listing}");
            var many = await Get(api.Anonymous(), "/api/publicSalons");

            foreach (var record in new[] { one, many[0] })
            {
                IsNull(record, "phone");
                IsNull(record, "whatsAppNumber");
                Assert.Equal(0, record.GetProperty("categories").GetArrayLength());
                Assert.EndsWith("Z", record.GetProperty("updatedAt").GetString());
            }

            // Searching by the hidden number must not reveal whose it is.
            var search = await Get(api.Anonymous(), "/api/publicSalons/search?q=2400");
            Assert.Equal(0, search.GetArrayLength());
        }

        [SqlServerFact]
        public async Task Without_consent_no_anonymous_endpoint_returns_a_number_or_the_email()
        {
            var (api, s, listing) = await SetUpAsync();
            await using var _ = api;

            var all = await EverythingPublic(api, s, listing);

            Assert.DoesNotContain("9222 2222", all); // "+" is escaped in JSON; the digits are not
            Assert.DoesNotContain("2400 0000", all);
            Assert.DoesNotContain(Email, all);
            var record = await Get(api.Anonymous(), $"/api/publicSalons/{listing}");
            Assert.Equal(new[] { "Hair" },
                record.GetProperty("categories").EnumerateArray().Select(c => c.GetString()!).ToArray());
        }

        [SqlServerFact]
        public async Task The_owner_can_publish_and_withdraw_the_phone()
        {
            var (api, s, listing) = await SetUpAsync();
            await using var _ = api;
            var owner = await api.SignInAsSeededAsync(s.SalonUserId);
            var url = $"/api/publicSalons/{listing}";
            var before = (await Get(api.Anonymous(), url)).GetProperty("updatedAt").GetDateTime();

            Assert.Equal(HttpStatusCode.OK,
                (await owner.PutAsJsonAsync("/api/owner/salon", Profile(showPhone: true))).StatusCode);

            var shown = await Get(api.Anonymous(), url);
            Assert.Equal(Phone, shown.GetProperty("phone").GetString());
            Assert.True(shown.GetProperty("updatedAt").GetDateTime() > before);
            IsNull(shown, "whatsAppNumber"); // consent for one is not consent for the other
            var options = await Get(api.Anonymous(), $"/api/catalog/salons/{s.SalonId}/booking-options");
            Assert.Equal(Phone, options.GetProperty("salon").GetProperty("phone").GetString());
            Assert.DoesNotContain(Email, await EverythingPublic(api, s, listing));

            // A client that does not know the new fields must not change the consent.
            await owner.PutAsJsonAsync("/api/owner/salon", new { name = "Test Salon", phone = Phone });
            Assert.Equal(Phone, (await Get(api.Anonymous(), url)).GetProperty("phone").GetString());

            await owner.PutAsJsonAsync("/api/owner/salon", Profile(showPhone: false));
            IsNull(await Get(api.Anonymous(), url), "phone");
        }

        [SqlServerFact]
        public async Task WhatsApp_is_public_only_after_the_owner_confirms_it()
        {
            var (api, s, listing) = await SetUpAsync();
            await using var _ = api;
            var owner = await api.SignInAsSeededAsync(s.SalonUserId);
            var url = $"/api/publicSalons/{listing}";
            Task<HttpResponseMessage> Save(string? number, bool? confirm = null) =>
                owner.PutAsJsonAsync("/api/owner/salon", Profile(whatsApp: number, confirm: confirm));

            Assert.Equal(HttpStatusCode.BadRequest, (await Save("+968 9333 3333")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Save("93333333", true)).StatusCode);
            IsNull(await Get(api.Anonymous(), url), "whatsAppNumber");

            Assert.Equal(HttpStatusCode.OK, (await Save("+968 9333 3333", true)).StatusCode);
            var record = await Get(api.Anonymous(), url);
            Assert.Equal("+96893333333", record.GetProperty("whatsAppNumber").GetString());
            IsNull(record, "phone");

            // A different number needs a new confirmation; an empty string removes it.
            Assert.Equal(HttpStatusCode.BadRequest, (await Save("+968 9444 4444")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Save("")).StatusCode);
            IsNull(await Get(api.Anonymous(), url), "whatsAppNumber");
        }

        [SqlServerFact]
        public async Task A_suspended_salon_publishes_nothing_despite_consent()
        {
            var (api, s, listing) = await SetUpAsync();
            await using var _ = api;
            await using (var context = api.Database.NewContext())
                await context.Salons.Where(x => x.Id == s.SalonId).ExecuteUpdateAsync(u => u
                    .SetProperty(x => x.ShowPhonePublicly, true)
                    .SetProperty(x => x.WhatsAppNumber, "+96893333333")
                    .SetProperty(x => x.WhatsAppConfirmedAt, (DateTime?)DateTime.UtcNow)
                    .SetProperty(x => x.IsVerified, false));

            var record = await Get(api.Anonymous(), $"/api/publicSalons/{listing}");

            IsNull(record, "phone");
            IsNull(record, "whatsAppNumber");
            Assert.Equal(0, record.GetProperty("categories").GetArrayLength());
        }

        [SqlServerFact]
        public async Task Only_the_salons_own_owner_can_change_what_is_public()
        {
            var (api, _, listing) = await SetUpAsync();
            await using var __ = api;
            var (customer, _, _) = await api.UserAsync();
            var (otherOwner, _, _) = await api.UserAsync(UserRole.Salon); // an owner without this salon

            Assert.Equal(HttpStatusCode.Unauthorized,
                (await api.Anonymous().PutAsJsonAsync("/api/owner/salon", Profile(showPhone: true))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await customer.PutAsJsonAsync("/api/owner/salon", Profile(showPhone: true))).StatusCode);
            Assert.False((await otherOwner.PutAsJsonAsync("/api/owner/salon", Profile(showPhone: true))).IsSuccessStatusCode);

            IsNull(await Get(api.Anonymous(), $"/api/publicSalons/{listing}"), "phone");
        }

        [SqlServerFact]
        public async Task A_claimant_does_not_learn_the_listing_number_but_the_admin_does()
        {
            await using var api = await ApiHost.CreateAsync();
            var admin = await api.AdminAsync();
            var listing = await api.ListingAsync();
            var (claimant, _, _) = await api.UserAsync();
            var submitted = await claimant.PostAsJsonAsync($"/api/publicSalons/{listing}/claims",
                new { name = "Aisha", phone = "+968 9000 0000", businessName = "Aisha Beauty" });
            var claimId = (await ApiHost.Json(submitted)).GetProperty("claimId").GetGuid();

            var mine = await Get(claimant, "/api/claims/mine");
            var detail = await Get(admin, $"/api/admin/claims/{claimId}");

            IsNull(mine.GetProperty("claims")[0], "listingPhone");
            Assert.Equal("+968 2400 0000", detail.GetProperty("claim").GetProperty("listingPhone").GetString());
        }
    }
}
