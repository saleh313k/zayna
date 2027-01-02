using Microsoft.Extensions.Configuration;
using Xunit;
using Zayna.API.Mapping;
using Zayna.Core.Interfaces;
using ZAYNA.Core.Entities;
using ZAYNA.Core.Enums;
using ZAYNA.Infrastructure.Services;

namespace ZAYNA.Tests
{
    public class BookingPhoneRuleTests
    {
        private static readonly DateTime Day = new(2030, 1, 8);

        private sealed class At : ISalonClock
        {
            public At(DateTime now) => LocalNow = now;
            public DateTime LocalNow { get; }
        }

        // The appointment is 10:00-10:30.
        private static string? Phone(BookingStatus status, TimeSpan now, bool forCustomer, bool published = false)
        {
            var booking = new Booking
            {
                Status = status, BookingDate = Day,
                StartTime = TimeSpan.FromHours(10), EndTime = new TimeSpan(10, 30, 0),
                Salon = new Salon { ContactPhone = "123456", ShowPhonePublicly = published }
            };
            var policy = new BookingPolicy(new ConfigurationBuilder().Build());
            return BookingMapper.ToDto(booking, forCustomer, false, new At(Day + now), policy).Salon.Phone;
        }

        [Theory]
        [InlineData(BookingStatus.Pending)]
        [InlineData(BookingStatus.Confirmed)]
        [InlineData(BookingStatus.InProgress)]
        public void A_customer_sees_the_number_until_the_appointment_ends(BookingStatus status)
        {
            Assert.Equal("123456", Phone(status, new TimeSpan(9, 0, 0), forCustomer: true));
            Assert.Equal("123456", Phone(status, new TimeSpan(10, 29, 0), forCustomer: true));
            Assert.Null(Phone(status, new TimeSpan(10, 30, 0), forCustomer: true));
        }

        [Theory]
        [InlineData(BookingStatus.Completed)]
        [InlineData(BookingStatus.Cancelled)]
        [InlineData(BookingStatus.NoShow)]
        public void A_closed_booking_hides_it_even_when_the_salon_publishes_its_number(BookingStatus status)
        {
            Assert.Null(Phone(status, new TimeSpan(9, 0, 0), forCustomer: true));
            Assert.Null(Phone(status, new TimeSpan(9, 0, 0), forCustomer: true, published: true));
        }

        [Fact]
        public void Staff_and_admins_keep_the_number()
            => Assert.Equal("123456", Phone(BookingStatus.Cancelled, new TimeSpan(12, 0, 0), forCustomer: false));
    }
}
