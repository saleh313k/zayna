using Xunit;
using ZAYNA.Infrastructure.Services;

namespace ZAYNA.Tests
{
    public class PublicContactTests
    {
        [Fact]
        public void A_phone_needs_an_approved_salon_and_consent()
        {
            Assert.Equal("123456", PublicContact.Phone(true, true, "123456"));
            Assert.Null(PublicContact.Phone(true, false, "123456"));
            Assert.Null(PublicContact.Phone(false, true, "123456"));
            Assert.Null(PublicContact.Phone(true, true, "  "));
            Assert.Null(PublicContact.Phone(true, true, null));
        }

        [Fact]
        public void WhatsApp_needs_an_approved_salon_and_a_confirmation()
        {
            var when = new DateTime(2027, 1, 1);
            Assert.Equal("+96890000000", PublicContact.WhatsApp(true, "+96890000000", when));
            Assert.Null(PublicContact.WhatsApp(true, "+96890000000", null));
            Assert.Null(PublicContact.WhatsApp(false, "+96890000000", when));
            Assert.Null(PublicContact.WhatsApp(true, null, when));
        }

        [Theory]
        [InlineData("+968 9000-0000", "+96890000000")]
        [InlineData("+968 (9000) 0000", "+96890000000")]
        public void International_numbers_are_normalised(string input, string expected)
            => Assert.Equal(expected, PublicContact.NormalizeWhatsApp(input));

        [Theory]
        [InlineData("90000000")]
        [InlineData("+0968900000")]
        [InlineData("+968 call me")]
        [InlineData("")]
        [InlineData(null)]
        public void Other_input_is_refused(string? input) => Assert.Null(PublicContact.NormalizeWhatsApp(input));
    }
}
