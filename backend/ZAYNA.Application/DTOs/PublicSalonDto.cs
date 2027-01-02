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

        /// <summary>Categories of the claimed salon's active services; empty when unknown.</summary>
        public List<string> Categories { get; set; } = new();
        /// <summary>Only a number the owner confirmed, otherwise null.</summary>
        public string? WhatsAppNumber { get; set; }
        /// <summary>UTC. Last change to anything this record is built from.</summary>
        public DateTime? UpdatedAt { get; set; }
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