using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;
using Zayna.API.Controllers;
using Zayna.Core.Interfaces;
using Zayna.Infrastructure.Data;
using ZAYNA.Core.Entities;
using ZAYNA.Core.Enums;
using ZAYNA.Infrastructure.Data;
using ZAYNA.Infrastructure.Services;

namespace ZAYNA.Tests.Integration
{
    /// <summary>
    /// Runs only against a REAL SQL Server (locks, filtered indexes and concurrency cannot be faked). Set ZAYNA_TEST_SQL to a
    /// connection string without a database name. Without it the tests are reported as skipped, unless
    /// ZAYNA_REQUIRE_SQL_TESTS=true (CI), where they fail.
    /// </summary>
    public sealed class SqlServerFactAttribute : FactAttribute
    {
        public SqlServerFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ZAYNA_TEST_SQL")) &&
                Environment.GetEnvironmentVariable("ZAYNA_REQUIRE_SQL_TESTS") != "true")
                Skip = "Set ZAYNA_TEST_SQL to run the SQL Server integration tests.";
        }
    }

    /// <summary>The same rule as <see cref="SqlServerFactAttribute"/> for parameterised tests.</summary>
    public sealed class SqlServerTheoryAttribute : TheoryAttribute
    {
        public SqlServerTheoryAttribute() => Skip = new SqlServerFactAttribute().Skip;
    }

    /// <summary>One freshly migrated database per test, dropped afterwards.</summary>
    public sealed class TestDatabase : IAsyncDisposable
    {
        private readonly string _connectionString;

        private TestDatabase(string connectionString) => _connectionString = connectionString;

        public static async Task<TestDatabase> CreateAsync()
        {
            var server = Environment.GetEnvironmentVariable("ZAYNA_TEST_SQL")
                         ?? throw new InvalidOperationException("ZAYNA_TEST_SQL is required.");
            var builder = new SqlConnectionStringBuilder(server) { InitialCatalog = $"zayna_test_{Guid.NewGuid():N}" };
            var database = new TestDatabase(builder.ConnectionString);
            await using var context = database.NewContext();
            await context.Database.MigrateAsync();
            return database;
        }

        public string ConnectionString => _connectionString;

        /// <summary>A separate context = a separate "request".</summary>
        public ApplicationDbContext NewContext() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(_connectionString, b => b.MigrationsAssembly("ZAYNA.API"))
            .Options);

        public async ValueTask DisposeAsync()
        {
            await using var context = NewContext();
            await context.Database.EnsureDeletedAsync();
        }
    }

    public sealed class TestClock : ISalonClock
    {
        // A fixed morning, so the tests do not depend on the time of day they run.
        public DateTime LocalNow { get; set; } = new(2030, 1, 5, 6, 0, 0);
    }

    /// <summary>A verified salon (open 09:00-21:00 daily), one stylist, a 30 and a 60 minute service, one customer.</summary>
    public sealed class Scenario
    {
        public required Guid SalonUserId { get; init; }
        public required Guid SalonId { get; init; }
        public required Guid BranchId { get; init; }
        public required Guid StylistId { get; init; }
        public required Guid ShortServiceId { get; init; }
        public required Guid LongServiceId { get; init; }
        public required Guid CustomerId { get; init; }
        public TestClock Clock { get; } = new();
        public DateTime Day => Clock.LocalNow.Date.AddDays(3);

        private static BookingPolicy Policy => new(new ConfigurationBuilder().Build());

        public static async Task<Scenario> SeedAsync(TestDatabase database)
        {
            await using var context = database.NewContext();
            var owner = new User { FullName = "Owner", Email = "owner@example.test", Role = UserRole.Salon, IsEmailVerified = true };
            var salon = new Salon { User = owner, SalonName = "Test Salon", IsVerified = true };
            var branch = new Branch { Salon = salon, BranchName = "Main", City = "Muscat", IsActive = true };
            for (var day = 0; day <= 6; day++)
                branch.WorkingHours.Add(new BranchWorkingHours
                {
                    DayOfWeek = (System.DayOfWeek)day, OpenTime = TimeSpan.FromHours(9), CloseTime = TimeSpan.FromHours(21)
                });
            var shortService = new Service { Salon = salon, ServiceName = "Cut", DurationMinutes = 30, Price = 5m, IsActive = true };
            var longService = new Service { Salon = salon, ServiceName = "Colour", DurationMinutes = 60, Price = 20m, IsActive = true };
            var stylist = new Stylist
            {
                User = new User { FullName = "Stylist", Role = UserRole.Stylist },
                Salon = salon, Branch = branch, FullName = "Stylist", FullNameAr = "مصفف"
            };
            stylist.StylistServices.Add(new StylistService { Service = shortService });
            stylist.StylistServices.Add(new StylistService { Service = longService });
            var customerUser = new User { FullName = "Customer", Email = "customer@example.test", Role = UserRole.Customer, IsEmailVerified = true };
            var customer = new Customer { User = customerUser, FullName = "Customer" };

            context.Add(stylist);
            context.Add(customer);
            await context.SaveChangesAsync();

            return new Scenario
            {
                SalonUserId = owner.Id, SalonId = salon.Id, BranchId = branch.Id, StylistId = stylist.Id,
                ShortServiceId = shortService.Id, LongServiceId = longService.Id, CustomerId = customer.Id
            };
        }

        public BookingService Service(ApplicationDbContext context) =>
            new(context, new GenericRepository<StylistOffDay>(context), Clock, Policy);

        public OwnerController Owner(ApplicationDbContext context) => new(context, Clock, Policy)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, SalonUserId.ToString()),
                        new Claim(ClaimTypes.Role, nameof(UserRole.Salon))
                    }, "test"))
                }
            }
        };

        public Booking NewBooking(int hour, int minute = 0, bool longService = false) => new()
        {
            CustomerId = CustomerId, SalonId = SalonId, BranchId = BranchId, StylistId = StylistId,
            ServiceId = longService ? LongServiceId : ShortServiceId,
            BookingDate = Day,
            StartTime = new TimeSpan(hour, minute, 0),
            EndTime = new TimeSpan(hour, minute, 0) + TimeSpan.FromMinutes(longService ? 60 : 30),
            TotalPrice = longService ? 20m : 5m,
            PaymentType = PaymentType.InPerson
        };

        public async Task<Booking> BookAsync(TestDatabase database, int hour, int minute = 0, bool longService = false)
        {
            await using var context = database.NewContext();
            return await Service(context).CreateBookingAsync(NewBooking(hour, minute, longService));
        }
    }
}
