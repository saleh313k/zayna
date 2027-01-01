namespace ZAYNA.Core.Entities
{
    public enum SalonClaimStatus { Pending = 0, Approved = 1, Rejected = 2, Cancelled = 3, Expired = 4 }

    public enum ClaimVerificationMethod { None = 0, BusinessPhoneCall = 1, Documents = 2, InPerson = 3 }

    /// <summary>A signed-in customer's request to own a public directory listing.</summary>
    public class SalonClaim
    {
        public Guid Id { get; set; }
        public Guid PublicSalonId { get; set; }
        public Guid ClaimantUserId { get; set; }

        public string ClaimantName { get; set; } = string.Empty;
        public string ClaimantPhone { get; set; } = string.Empty;
        public string BusinessName { get; set; } = string.Empty;
        public string? City { get; set; }
        public string? Note { get; set; }

        public SalonClaimStatus Status { get; set; }

        // Verification: recorded by an admin, required before approval. The claimant is verified once
        // VerificationMethod is not None.
        public ClaimVerificationMethod VerificationMethod { get; set; }
        public string VerificationCodeHash { get; set; } = string.Empty; // the code itself is never stored
        public int VerificationAttempts { get; set; }
        public DateTime? VerifiedAt { get; set; }
        public Guid? VerifiedByUserId { get; set; }

        public DateTime? DecidedAt { get; set; }
        public Guid? DecidedByUserId { get; set; }
        public string? DecisionReason { get; set; }
        public Guid? SalonId { get; set; } // the salon created on approval

        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    }

    /// <summary>Append-only history of everything that happened to a claim.</summary>
    public class SalonClaimAudit
    {
        public Guid Id { get; set; }
        public Guid ClaimId { get; set; }
        public Guid? ActorUserId { get; set; } // null: done by the system (expiry)
        public string Action { get; set; } = string.Empty;
        public string? Details { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
