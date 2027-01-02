using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Core.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Zayna.Core.Interfaces;
using ZAYNA.Core.Entities;
using ZAYNA.Core.Enums;

namespace ZAYNA.Tests.Integration
{
    /// <summary>The REAL application (routing, authentication, roles, rate limiting) on its own SQL Server database.</summary>
    public sealed class ApiHost : IAsyncDisposable
    {
        private const string Password = "Test-password-1!";
        private const string AdminEmail = "admin@example.test";
        private static int _nextAddress;

        private readonly WebApplicationFactory<Program> _factory;
        public TestDatabase Database { get; }

        private ApiHost(TestDatabase database, WebApplicationFactory<Program> factory)
        {
            Database = database;
            _factory = factory;
        }

        /// <summary>Only Google's signature check is replaced; everything after it is the real sign-in.</summary>
        private sealed class FakeGoogle : IGoogleTokenVerifier
        {
            public Task<GoogleIdentity?> VerifyAsync(string idToken) => Task.FromResult<GoogleIdentity?>(
                idToken == "admin" ? new GoogleIdentity("admin-subject", AdminEmail, true, "Admin") : null);
        }

        public static async Task<ApiHost> CreateAsync(ISalonClock? clock = null)
        {
            var database = await TestDatabase.CreateAsync();
            var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(web =>
            {
                web.UseEnvironment("Testing");
                web.UseSetting("ConnectionStrings:DefaultConnection", database.ConnectionString);
                web.UseSetting("JwtSettings:SecretKey", Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + Guid.NewGuid().ToString("N"));
                web.UseSetting("Admin:Email", AdminEmail);
                web.UseSetting("Notifications:RemindersEnabled", "false");
                web.UseSetting("Proxy:TrustForwardedHeaders", "true"); // lets each test client have its own address
                web.ConfigureTestServices(services =>
                {
                    services.AddScoped<IGoogleTokenVerifier, FakeGoogle>();
                    if (clock != null) services.AddSingleton(clock); // the last registration wins
                });
            });
            return new ApiHost(database, factory);
        }

        public HttpClient Anonymous()
        {
            var client = _factory.CreateClient();
            var n = Interlocked.Increment(ref _nextAddress);
            client.DefaultRequestHeaders.Add("X-Forwarded-For", $"10.{n / 65536 % 256}.{n / 256 % 256}.{n % 256}");
            return client;
        }

        public async Task<HttpClient> AdminAsync()
        {
            var client = Anonymous();
            var response = await client.PostAsJsonAsync("/api/auth/google", new { idToken = "admin" });
            await Use(client, response);
            return client;
        }

        public async Task<(HttpClient Client, Guid UserId, string Email)> UserAsync(
            UserRole role = UserRole.Customer, bool verified = true)
        {
            var email = $"user-{Guid.NewGuid():N}@example.test";
            var user = new User
            {
                Email = email, FullName = "Test User", Role = role, IsActive = true, IsEmailVerified = verified,
                PasswordHash = BCrypt.Net.BCrypt.EnhancedHashPassword(Password, 4)
            };
            await using (var context = Database.NewContext())
            {
                context.Users.Add(user);
                if (role == UserRole.Customer)
                    context.Customers.Add(new Customer { User = user, FullName = user.FullName });
                await context.SaveChangesAsync();
            }

            return (await SignInAsync(email), user.Id, email);
        }

        /// <summary>Signs in a user that a test seeded directly (without a password).</summary>
        public async Task<HttpClient> SignInAsSeededAsync(Guid userId)
        {
            await using var context = Database.NewContext();
            var user = await context.Users.FindAsync(userId);
            user!.PasswordHash = BCrypt.Net.BCrypt.EnhancedHashPassword(Password, 4);
            await context.SaveChangesAsync();
            return await SignInAsync(user.Email!);
        }

        public async Task<HttpClient> SignInAsync(string email)
        {
            var client = Anonymous();
            var response = await client.PostAsJsonAsync("/api/auth/login-email", new { email, password = Password });
            await Use(client, response);
            return client;
        }

        public async Task<Guid> ListingAsync(string name = "Listed Salon")
        {
            var listing = new PublicSalon
            {
                Id = Guid.NewGuid(), Name = name, Phone = "+968 2400 0000", Address = "Main street, Muscat",
                CreatedAt = DateTime.UtcNow
            };
            await using var context = Database.NewContext();
            context.PublicSalons.Add(listing);
            await context.SaveChangesAsync();
            return listing.Id;
        }

        public static async Task<JsonElement> Json(HttpResponseMessage response) =>
            await response.Content.ReadFromJsonAsync<JsonElement>();

        private static async Task Use(HttpClient client, HttpResponseMessage response)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.IsSuccessStatusCode, $"Sign-in failed: {(int)response.StatusCode} {body}");
            using var json = JsonDocument.Parse(body);
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", json.RootElement.GetProperty("token").GetString());
        }

        public async ValueTask DisposeAsync()
        {
            await _factory.DisposeAsync();
            await Database.DisposeAsync();
        }
    }
}
