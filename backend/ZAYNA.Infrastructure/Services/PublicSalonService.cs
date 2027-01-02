using Application.DTOs;
using Core.Entities;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.Infrastructure.Services
{
    /// <summary>The public directory, with whether each listing has been claimed and can be booked.</summary>
    public class PublicSalonService
    {
        private readonly ApplicationDbContext _context;

        public PublicSalonService(ApplicationDbContext context) => _context = context;

        public async Task<List<PublicSalonDto>> GetAllAsync(string? city = null)
        {
            var items = await MapAsync(await _context.PublicSalons.AsNoTracking().ToListAsync());
            if (string.IsNullOrWhiteSpace(city)) return items;

            var term = city.Trim();
            bool Has(string? value) => value != null && value.Contains(term, StringComparison.OrdinalIgnoreCase);

            // Listings without a stored city are still found through their address.
            return items.Where(s => Has(s.City) || Has(s.CityAr) || (s.City == null && s.CityAr == null && Has(s.Address)))
                .ToList();
        }

        public async Task<PublicSalonDto?> GetByIdAsync(Guid id)
        {
            var listing = await _context.PublicSalons.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
            return listing == null ? null : (await MapAsync(new List<PublicSalon> { listing }))[0];
        }

        public async Task<List<PublicSalonDto>> SearchAsync(string? q)
        {
            if (string.IsNullOrWhiteSpace(q))
                return await GetAllAsync();

            return await MapAsync(await _context.PublicSalons.AsNoTracking()
                .Where(x =>
                    (x.Name != null && x.Name.Contains(q)) ||
                    (x.NameAr != null && x.NameAr.Contains(q)) ||
                    // Not the phone: matching it would reveal numbers that are not public.
                    (x.Address != null && x.Address.Contains(q)))
                .ToListAsync());
        }

        public async Task<List<PublicSalonDto>> GetNearbyAsync(double lat, double lng, double radiusKm)
        {
            var data = await _context.PublicSalons.AsNoTracking()
                .Where(x =>
                    x.Lat != null &&
                    x.Lng != null &&
                    (6371 * Math.Acos(
                        Math.Cos(lat * Math.PI / 180) *
                        Math.Cos(x.Lat.Value * Math.PI / 180) *
                        Math.Cos((x.Lng.Value - lng) * Math.PI / 180) +
                        Math.Sin(lat * Math.PI / 180) *
                        Math.Sin(x.Lat.Value * Math.PI / 180)
                    )) <= radiusKm)
                .ToListAsync();

            return await MapAsync(data);
        }

        private async Task<List<PublicSalonDto>> MapAsync(List<PublicSalon> listings)
        {
            // Only claimed salons are read; what is private about them (owner, contacts) is not selected.
            var linked = await _context.Salons.AsNoTracking()
                .Where(s => s.PublicSalonId != null)
                .Select(s => new
                {
                    ListingId = s.PublicSalonId!.Value,
                    s.Id,
                    s.SalonNameAr,
                    s.IsVerified,
                    s.ShowPhonePublicly,
                    s.ContactPhone,
                    s.WhatsAppNumber,
                    s.WhatsAppConfirmedAt,
                    UpdatedAt = s.UpdatedAt,
                    BranchesUpdatedAt = s.Branches.Max(b => (DateTime?)b.UpdatedAt),
                    ServicesUpdatedAt = s.Services.Max(v => (DateTime?)v.UpdatedAt),
                    StylistsUpdatedAt = s.Stylists.Max(st => (DateTime?)st.UpdatedAt),
                    Categories = s.Services.Where(v => v.IsActive && v.Category != null).Select(v => v.Category).ToList(),
                    City = s.Branches.Where(b => b.IsActive).Select(b => b.City).FirstOrDefault(),
                    // Same rule as the booking catalog.
                    Bookable = s.IsVerified && s.Stylists.Any(st => st.IsActive && st.BranchId != null &&
                        st.StylistServices.Any(ss => ss.Service.IsActive))
                })
                .ToDictionaryAsync(s => s.ListingId);

            return listings.Select(x =>
            {
                var salon = linked.GetValueOrDefault(x.Id);
                return new PublicSalonDto
                {
                    Id = x.Id,
                    PlaceId = x.PlaceId,
                    Name = x.Name,
                    NameAr = x.NameAr ?? salon?.SalonNameAr,
                    City = x.City ?? salon?.City,
                    CityAr = x.CityAr,
                    Address = x.Address,
                    Lat = x.Lat,
                    Lng = x.Lng,
                    // The imported number is never published: nobody has given permission for it.
                    Phone = salon == null ? null
                        : PublicContact.Phone(salon.IsVerified, salon.ShowPhonePublicly, salon.ContactPhone),
                    WhatsAppNumber = salon == null ? null
                        : PublicContact.WhatsApp(salon.IsVerified, salon.WhatsAppNumber, salon.WhatsAppConfirmedAt),
                    Categories = salon?.IsVerified != true ? new List<string>()
                        : salon.Categories.Select(c => c!.Trim()).Where(c => c.Length > 0)
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToList(),
                    UpdatedAt = Latest(x.UpdatedAt ?? x.CreatedAt, salon?.UpdatedAt, salon?.BranchesUpdatedAt,
                        salon?.ServicesUpdatedAt, salon?.StylistsUpdatedAt),
                    Website = x.Website,
                    PhotoURL = x.PhotoURL,
                    OpeningHours = x.OpeningHours,
                    Rating = x.Rating,
                    Reviews = x.Reviews,
                    IsClaimed = salon != null,
                    IsActive = salon?.Bookable == true,
                    SalonId = salon?.Bookable == true ? salon.Id : null
                };
            }).ToList();
        }

        // Stored as UTC; marked as such so that it serialises with "Z". Null when no date was ever recorded.
        private static DateTime? Latest(params DateTime?[] values)
        {
            var latest = values.Max();
            return latest is null || latest.Value.Year < 2000 ? null : DateTime.SpecifyKind(latest.Value, DateTimeKind.Utc);
        }
    }
}
