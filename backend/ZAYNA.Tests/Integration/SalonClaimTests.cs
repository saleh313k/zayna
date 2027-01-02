using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;
using ZAYNA.Core.Entities;
using ZAYNA.Core.Enums;
using ZAYNA.Infrastructure.Services;

namespace ZAYNA.Tests.Integration
{
    public class SalonClaimTests
    {
        private static object Form(string name = "Aisha") =>
            new { name, phone = "+968 9000 0000", businessName = "Aisha Beauty", city = "Muscat" };

        private static Task<HttpResponseMessage> Submit(HttpClient client, Guid listing) =>
            client.PostAsJsonAsync($"/api/publicsalons/{listing}/claims", Form());

        private static async Task<(Guid Id, string Code)> Submitted(HttpClient client, Guid listing)
        {
            var response = await Submit(client, listing);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var json = await ApiHost.Json(response);
            return (json.GetProperty("claimId").GetGuid(), json.GetProperty("verificationCode").GetString()!);
        }

        private static Task<HttpResponseMessage> Verify(HttpClient admin, Guid claim, string code) =>
            admin.PostAsJsonAsync($"/api/admin/claims/{claim}/verify", new { method = "BusinessPhoneCall", code });

        private static Task<HttpResponseMessage> Approve(HttpClient admin, Guid claim) =>
            admin.PostAsJsonAsync($"/api/admin/claims/{claim}/approve", new { });

        private static Task<HttpResponseMessage> Reject(HttpClient admin, Guid claim) =>
            admin.PostAsJsonAsync($"/api/admin/claims/{claim}/reject", new { reason = "Could not confirm." });

        private static async Task Expect(HttpStatusCode status, string code, HttpResponseMessage response)
        {
            Assert.Equal(status, response.StatusCode);
            Assert.Equal(code, (await ApiHost.Json(response)).GetProperty("code").GetString());
        }

        [SqlServerFact]
        public async Task An_approved_claimant_becomes_the_owner_of_exactly_that_salon()
        {
            await using var api = await ApiHost.CreateAsync();
            var admin = await api.AdminAsync();
            var listing = await api.ListingAsync("Rose Salon");
            var (claimant, userId, email) = await api.UserAsync();
            var (claimId, code) = await Submitted(claimant, listing);

            Assert.Equal(HttpStatusCode.OK, (await Verify(admin, claimId, code)).StatusCode);
            var approved = await Approve(admin, claimId);
            Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
            var salonId = (await ApiHost.Json(approved)).GetProperty("salonId").GetGuid();

            // The old token still says "Customer": it stops working and the claimant signs in again.
            Assert.Equal(HttpStatusCode.Unauthorized, (await claimant.GetAsync("/api/claims/mine")).StatusCode);
            var owner = await api.SignInAsync(email);
            var mine = await ApiHost.Json(await owner.GetAsync("/api/owner/salon"));
            Assert.Equal(salonId, mine.GetProperty("salon").GetProperty("id").GetGuid());

            var notices = await (await owner.GetAsync("/api/notifications")).Content.ReadAsStringAsync();
            Assert.Contains("Salon claim approved", notices);

            var detail = await ApiHost.Json(await admin.GetAsync($"/api/admin/claims/{claimId}"));
            Assert.Equal(new[] { "Submitted", "Verified", "Approved" },
                detail.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("action").GetString()!).ToArray());
            Assert.Equal("Approved", detail.GetProperty("claim").GetProperty("status").GetString());

            var state = await ApiHost.Json(await api.Anonymous().GetAsync($"/api/publicsalons/{listing}/claim-status"));
            Assert.True(state.GetProperty("claimed").GetBoolean());
            var (other, _, _) = await api.UserAsync();
            await Expect(HttpStatusCode.Conflict, "LISTING_ALREADY_CLAIMED", await Submit(other, listing));

            await using var context = api.Database.NewContext();
            var salon = await context.Salons.SingleAsync(s => s.PublicSalonId == listing);
            Assert.Equal(userId, salon.UserId);
            Assert.Equal(UserRole.Salon, (await context.Users.SingleAsync(u => u.Id == userId)).Role);
        }

        [SqlServerFact]
        public async Task One_owner_gets_no_access_to_another_claimed_salon()
        {
            await using var api = await ApiHost.CreateAsync();
            var admin = await api.AdminAsync();

            async Task<(HttpClient Owner, Guid SalonId)> ClaimAsync(string name)
            {
                var listing = await api.ListingAsync(name);
                var (claimant, _, email) = await api.UserAsync();
                var (claimId, code) = await Submitted(claimant, listing);
                await Verify(admin, claimId, code);
                var approved = await ApiHost.Json(await Approve(admin, claimId));
                return (await api.SignInAsync(email), approved.GetProperty("salonId").GetGuid());
            }

            var first = await ClaimAsync("First");
            var second = await ClaimAsync("Second");

            Assert.Equal(HttpStatusCode.OK, (await first.Owner.GetAsync($"/api/booking/salon/{first.SalonId}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await second.Owner.GetAsync($"/api/booking/salon/{first.SalonId}")).StatusCode);
            var mine = await ApiHost.Json(await second.Owner.GetAsync("/api/owner/salon"));
            Assert.Equal(second.SalonId, mine.GetProperty("salon").GetProperty("id").GetGuid());
        }

        [SqlServerFact]
        public async Task Only_verified_customers_can_claim_and_only_admins_can_decide()
        {
            await using var api = await ApiHost.CreateAsync();
            var listing = await api.ListingAsync();
            var (claimant, _, _) = await api.UserAsync();
            var (stranger, _, _) = await api.UserAsync();
            var (unverified, _, _) = await api.UserAsync(verified: false);
            var (salonOwner, _, _) = await api.UserAsync(UserRole.Salon);

            Assert.Equal(HttpStatusCode.Unauthorized, (await Submit(api.Anonymous(), listing)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Submit(salonOwner, listing)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Submit(await api.AdminAsync(), listing)).StatusCode);
            await Expect(HttpStatusCode.Forbidden, "EMAIL_NOT_VERIFIED", await Submit(unverified, listing));
            await Expect(HttpStatusCode.NotFound, "LISTING_NOT_FOUND", await Submit(claimant, Guid.NewGuid()));

            var (claimId, code) = await Submitted(claimant, listing);

            // Not even the claimant, knowing the code, can verify or approve their own claim.
            Assert.Equal(HttpStatusCode.Forbidden, (await Verify(claimant, claimId, code)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Approve(claimant, claimId)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Reject(claimant, claimId)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await claimant.GetAsync("/api/admin/claims")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await claimant.GetAsync($"/api/admin/claims/{claimId}")).StatusCode);

            await Expect(HttpStatusCode.NotFound, "CLAIM_NOT_FOUND",
                await stranger.PostAsync($"/api/claims/{claimId}/cancel", null));
            var others = await ApiHost.Json(await stranger.GetAsync("/api/claims/mine"));
            Assert.Equal(0, others.GetProperty("claims").GetArrayLength());

            var mine = await (await claimant.GetAsync("/api/claims/mine")).Content.ReadAsStringAsync();
            Assert.DoesNotContain(code, mine);
            Assert.Equal(HttpStatusCode.OK, (await claimant.PostAsync($"/api/claims/{claimId}/cancel", null)).StatusCode);
            await Submitted(stranger, listing); // the listing is free again
        }

        [SqlServerFact]
        public async Task Extra_fields_in_the_request_cannot_raise_privileges()
        {
            await using var api = await ApiHost.CreateAsync();
            var listing = await api.ListingAsync();
            var (claimant, userId, _) = await api.UserAsync();
            var (_, victimId, _) = await api.UserAsync();

            var response = await claimant.PostAsJsonAsync($"/api/publicsalons/{listing}/claims", new
            {
                name = "Eve", phone = "+968 9000 0001", businessName = "Eve Salon",
                claimantUserId = victimId, status = "Approved", role = "Admin", verificationMethod = "InPerson"
            });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            await using var context = api.Database.NewContext();
            var claim = await context.SalonClaims.SingleAsync();
            Assert.Equal(userId, claim.ClaimantUserId);
            Assert.Equal(SalonClaimStatus.Pending, claim.Status);
            Assert.Equal(ClaimVerificationMethod.None, claim.VerificationMethod);
            Assert.Equal(UserRole.Customer, (await context.Users.SingleAsync(u => u.Id == userId)).Role);
            Assert.False(await context.Salons.AnyAsync(s => s.PublicSalonId == listing));
        }

        [SqlServerFact]
        public async Task A_claim_needs_verification_and_wrong_codes_are_limited()
        {
            await using var api = await ApiHost.CreateAsync();
            var admin = await api.AdminAsync();
            var (claimant, _, _) = await api.UserAsync();
            var (claimId, code) = await Submitted(claimant, await api.ListingAsync());

            await Expect(HttpStatusCode.Conflict, "CLAIM_NOT_VERIFIED", await Approve(admin, claimId));

            var wrong = code == "000000" ? "111111" : "000000";
            for (var i = 0; i < SalonClaimService.MaxCodeAttempts; i++)
                await Expect(HttpStatusCode.BadRequest, "CODE_INVALID", await Verify(admin, claimId, wrong));
            await Expect(HttpStatusCode.Conflict, "CODE_ATTEMPTS_EXCEEDED", await Verify(admin, claimId, code));

            await Expect(HttpStatusCode.BadRequest, "NOTE_REQUIRED",
                await admin.PostAsJsonAsync($"/api/admin/claims/{claimId}/verify", new { method = "Documents" }));
            var documents = await admin.PostAsJsonAsync($"/api/admin/claims/{claimId}/verify",
                new { method = "Documents", note = "Commercial registration checked." });
            Assert.Equal(HttpStatusCode.OK, documents.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Approve(admin, claimId)).StatusCode);
        }

        [SqlServerFact]
        public async Task Many_users_claiming_one_salon_at_once_leave_one_pending_claim()
        {
            await using var api = await ApiHost.CreateAsync();
            var listing = await api.ListingAsync();
            var users = new List<HttpClient>();
            for (var i = 0; i < 6; i++) users.Add((await api.UserAsync()).Client);

            var responses = await Task.WhenAll(users.Select(u => Submit(u, listing)));

            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
            Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created),
                r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        }

        [SqlServerFact]
        public async Task One_user_cannot_hold_two_pending_claims()
        {
            await using var api = await ApiHost.CreateAsync();
            var first = await api.ListingAsync("One");
            var second = await api.ListingAsync("Two");
            var (claimant, _, _) = await api.UserAsync();

            var responses = await Task.WhenAll(Submit(claimant, first), Submit(claimant, second));

            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        }

        [SqlServerFact]
        public async Task Simultaneous_decisions_cannot_both_apply()
        {
            await using var api = await ApiHost.CreateAsync();
            var admin = await api.AdminAsync();

            for (var round = 0; round < 3; round++)
            {
                var listing = await api.ListingAsync($"Round {round}");
                var (claimant, userId, _) = await api.UserAsync();
                var (claimId, code) = await Submitted(claimant, listing);
                await Verify(admin, claimId, code);

                var responses = await Task.WhenAll(Approve(admin, claimId), Approve(admin, claimId), Reject(admin, claimId));

                Assert.Single(responses, r => r.IsSuccessStatusCode);
                Assert.All(responses.Where(r => !r.IsSuccessStatusCode),
                    r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
                await using var context = api.Database.NewContext();
                var claim = await context.SalonClaims.SingleAsync(c => c.Id == claimId);
                var owns = await context.Salons.AnyAsync(s => s.UserId == userId);
                var role = (await context.Users.SingleAsync(u => u.Id == userId)).Role;
                Assert.Equal(claim.Status == SalonClaimStatus.Approved, owns);
                Assert.Equal(owns ? UserRole.Salon : UserRole.Customer, role);
            }
        }

        [SqlServerFact]
        public async Task An_account_that_got_a_salon_meanwhile_cannot_be_approved()
        {
            await using var api = await ApiHost.CreateAsync();
            var admin = await api.AdminAsync();
            var (claimant, userId, _) = await api.UserAsync();
            var (claimId, code) = await Submitted(claimant, await api.ListingAsync());
            await Verify(admin, claimId, code);

            await using (var context = api.Database.NewContext())
            {
                context.Salons.Add(new Salon { UserId = userId, SalonName = "Registered meanwhile" });
                await context.SaveChangesAsync();
            }

            await Expect(HttpStatusCode.Conflict, "SALON_EXISTS", await Approve(admin, claimId));
        }

        [SqlServerFact]
        public async Task Expired_and_rejected_claims_free_the_listing_but_a_rejected_user_must_wait()
        {
            await using var api = await ApiHost.CreateAsync();
            var admin = await api.AdminAsync();
            var listing = await api.ListingAsync();
            var (first, _, _) = await api.UserAsync();
            var (second, _, _) = await api.UserAsync();
            var (expiredId, _) = await Submitted(first, listing);

            await using (var context = api.Database.NewContext())
                await context.SalonClaims.Where(c => c.Id == expiredId)
                    .ExecuteUpdateAsync(u => u.SetProperty(c => c.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));

            var (claimId, _) = await Submitted(second, listing);
            await Expect(HttpStatusCode.Conflict, "CLAIM_NOT_PENDING", await Approve(admin, expiredId));
            Assert.Equal(HttpStatusCode.OK, (await Reject(admin, claimId)).StatusCode);
            await Expect(HttpStatusCode.Conflict, "CLAIM_COOLDOWN", await Submit(second, listing));
            await Submitted(first, listing);
        }

        [SqlServerFact]
        public async Task Messages_follow_the_accept_language_header()
        {
            await using var api = await ApiHost.CreateAsync();
            var (claimant, _, _) = await api.UserAsync();
            claimant.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar-OM");

            var error = await ApiHost.Json(await Submit(claimant, Guid.NewGuid()));

            Assert.Equal("LISTING_NOT_FOUND", error.GetProperty("code").GetString());
            Assert.Equal("لم يتم العثور على هذا الصالون في الدليل.", error.GetProperty("message").GetString());
        }

        [SqlServerFact]
        public async Task Claim_submissions_are_rate_limited()
        {
            await using var api = await ApiHost.CreateAsync();
            var (claimant, _, _) = await api.UserAsync();
            var last = HttpStatusCode.OK;

            for (var i = 0; i < 11; i++)
                last = (await Submit(claimant, Guid.NewGuid())).StatusCode;

            Assert.Equal(HttpStatusCode.TooManyRequests, last);
        }

        [SqlServerFact]
        public async Task Deleting_the_account_withdraws_its_claim_and_removes_the_personal_details()
        {
            await using var api = await ApiHost.CreateAsync();
            var (claimant, userId, _) = await api.UserAsync();
            await Submitted(claimant, await api.ListingAsync());

            await using (var context = api.Database.NewContext())
                await AccountDeletion.AnonymizeCustomerAsync(context,
                    await context.Users.SingleAsync(u => u.Id == userId),
                    await context.Customers.Include(c => c.User).SingleAsync(c => c.UserId == userId));

            await using var check = api.Database.NewContext();
            var claim = await check.SalonClaims.SingleAsync();
            Assert.Equal(SalonClaimStatus.Cancelled, claim.Status);
            Assert.Equal(string.Empty, claim.ClaimantPhone);
        }
    }
}
