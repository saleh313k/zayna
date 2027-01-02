using System.Text.RegularExpressions;

namespace ZAYNA.Infrastructure.Services
{
    /// <summary>
    /// The one rule for contact numbers on anonymous endpoints: nothing is public unless the owner of an approved salon
    /// said so. Unclaimed or imported listings have no owner, so they never show a number. Queries apply the phone rule
    /// inline (EF cannot call this): IsVerified and ShowPhonePublicly.
    /// </summary>
    public static class PublicContact
    {
        public static string? Phone(bool isVerified, bool showPhonePublicly, string? phone) =>
            isVerified && showPhonePublicly && !string.IsNullOrWhiteSpace(phone) ? phone : null;

        public static string? WhatsApp(bool isVerified, string? number, DateTime? confirmedAt) =>
            isVerified && confirmedAt != null && !string.IsNullOrWhiteSpace(number) ? number : null;

        /// <summary>"+968 9000-0000" becomes "+96890000000"; null when it is not an international number.</summary>
        public static string? NormalizeWhatsApp(string? input)
        {
            var compact = Regex.Replace(input ?? "", @"[\s\-()]", "");
            return Regex.IsMatch(compact, @"^\+[1-9][0-9]{7,14}$") ? compact : null;
        }
    }
}
