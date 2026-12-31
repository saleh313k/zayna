using Microsoft.EntityFrameworkCore;
using Xunit;
using ZAYNA.Core.Entities;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.Tests
{
    public class BookingConcurrencyModelTests
    {
        // Builds the model only; no database is contacted.
        [Fact]
        public void Booking_status_is_a_concurrency_token()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlServer("Server=unused;Database=unused")
                .Options;
            using var context = new ApplicationDbContext(options);

            var status = context.Model.FindEntityType(typeof(Booking))!.FindProperty(nameof(Booking.Status))!;

            Assert.True(status.IsConcurrencyToken);
        }
    }
}
