namespace Application.DTOs
{
    public class PublicSalonDto
    {
        public Guid Id { get; set; }
        public string? PlaceId { get; set; }

        public string? Name { get; set; }
        public string? NameAr { get; set; }
        public string? City { get; set; }
        public string? CityAr { get; set; }

        /// <summary>The listing has an owner: do not offer to claim it.</summary>
        public bool IsClaimed { get; set; }
        /// <summary>The owner's salon is approved and can be booked online now.</summary>
        public bool IsActive { get; set; }
        /// <summary>The bookable salon (for /book?salonId=), or null.</summary>
        public Guid? SalonId { get; set; }
        public string? Address { get; set; }
        public string? Phone { get; set; }
        public string? Website { get; set; }
        public double? Rating { get; set; }
        public double? Reviews { get; set; }

        public double? Lat { get; set; }
        public double? Lng { get; set; }


        public string? PhotoURL { get; set; }

        public string? OpeningHours { get; set; }


    }
}