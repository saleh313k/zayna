using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Core.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Storage;
using Zayna.Core.Exceptions;
using ZAYNA.Core.Enums;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.Infrastructure.Services
{
    public record SubmitClaimInput(string? Name, string? Phone, string? BusinessName, string? City, string? Note);

    /// <summary>The verification code is returned once, here, and never again.</summary>
    public record SubmittedClaim(SalonClaim Claim, string VerificationCode);

    /// <summary>
    /// Claiming a directory listing. Ownership stays where it always was (Salon.UserId): approval creates the salon
    /// for the claimant and links it to the listing. Rules that must hold under concurrency are enforced by the
    /// database: one pending claim per listing and per user, one salon per listing and per owner.
    /// </summary>
    public class SalonClaimService
    {
        public const int MaxCodeAttempts = 5;
        private const int RejectionCooldownDays = 30;

        private readonly ApplicationDbContext _context;
        private readonly int _expiryDays;

        public SalonClaimService(ApplicationDbContext context, IConfiguration configuration)
        {
            _context = context;
            _expiryDays = int.TryParse(configuration["Claims:ExpiryDays"], out var days) ? Math.Clamp(days, 1, 90) : 14;
        }

        // =====================================================================
        // CLAIMANT
        // =====================================================================

        public async Task<SubmittedClaim> SubmitAsync(Guid userId, Guid publicSalonId, SubmitClaimInput input)
        {
            var name = Required(input.Name, 2, 100);
            var business = Required(input.BusinessName, 2, 200);
            var phone = input.Phone?.Trim() ?? "";
            if (!Regex.IsMatch(phone, @"^\+?[0-9 ()\-]{6,20}$")) throw Invalid();
            var city = Optional(input.City, 100);
            var note = Optional(input.Note, 1000);

            await ExpireStaleAsync();

            if (!await _context.PublicSalons.AnyAsync(p => p.Id == publicSalonId))
                throw new AppException("LISTING_NOT_FOUND", "This salon listing was not found.", 404);

            await EnsureEligibleAsync(userId);

            if (await _context.Salons.AnyAsync(s => s.PublicSalonId == publicSalonId))
                throw AlreadyClaimed();

            var since = DateTime.UtcNow.AddDays(-RejectionCooldownDays);
            if (await _context.SalonClaims.AnyAsync(c => c.ClaimantUserId == userId && c.PublicSalonId == publicSalonId &&
                    c.Status == SalonClaimStatus.Rejected && c.DecidedAt > since))
                throw new AppException("CLAIM_COOLDOWN",
                    "Your earlier claim for this salon was rejected. Please contact support.", 409);

            if (await _context.SalonClaims.AnyAsync(c => c.ClaimantUserId == userId && c.Status == SalonClaimStatus.Pending))
                throw UserHasClaim();
            if (await _context.SalonClaims.AnyAsync(c => c.PublicSalonId == publicSalonId && c.Status == SalonClaimStatus.Pending))
                throw ListingHasClaim();

            var now = DateTime.UtcNow;
            var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
            var claim = new SalonClaim
            {
                Id = Guid.NewGuid(),
                PublicSalonId = publicSalonId,
                ClaimantUserId = userId,
                ClaimantName = name,
                ClaimantPhone = phone,
                BusinessName = business,
                City = city,
                Note = note,
                Status = SalonClaimStatus.Pending,
                CreatedAt = now,
                ExpiresAt = now.AddDays(_expiryDays)
            };
            claim.VerificationCodeHash = HashCode(claim.Id, code);

            _context.SalonClaims.Add(claim);
            Audit(claim, userId, "Submitted", null);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                // Someone else got there between the check and the insert: the unique indexes decide.
                throw ex.InnerException.Message.Contains("ClaimantUserId") ? UserHasClaim() : ListingHasClaim();
            }

            return new SubmittedClaim(claim, code);
        }

        public async Task<List<(SalonClaim Claim, PublicSalon Listing)>> GetMineAsync(Guid userId)
        {
            await ExpireStaleAsync();
            var claims = await _context.SalonClaims.AsNoTracking()
                .Where(c => c.ClaimantUserId == userId)
                .OrderByDescending(c => c.CreatedAt)
                .Take(20)
                .ToListAsync();
            return await WithListingsAsync(claims);
        }

        public async Task CancelAsync(Guid userId, Guid claimId)
        {
            await using var transaction = await LockClaimAsync(claimId);

            // Ownership is part of the lookup: someone else's claim "does not exist".
            var claim = await _context.SalonClaims.FirstOrDefaultAsync(c => c.Id == claimId && c.ClaimantUserId == userId)
                        ?? throw NotFound();
            EnsurePending(claim);

            claim.Status = SalonClaimStatus.Cancelled;
            claim.DecidedAt = DateTime.UtcNow;
            claim.DecidedByUserId = userId;
            Audit(claim, userId, "Cancelled", null);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        /// <summary>Public: can this listing still be claimed? Says nothing about who else has asked.</summary>
        public async Task<(bool Claimed, bool Pending)> GetListingStateAsync(Guid publicSalonId)
        {
            await ExpireStaleAsync();
            if (!await _context.PublicSalons.AnyAsync(p => p.Id == publicSalonId))
                throw new AppException("LISTING_NOT_FOUND", "This salon listing was not found.", 404);

            var claimed = await _context.Salons.AnyAsync(s => s.PublicSalonId == publicSalonId);
            var pending = await _context.SalonClaims.AnyAsync(
                c => c.PublicSalonId == publicSalonId && c.Status == SalonClaimStatus.Pending);
            return (claimed, pending);
        }

        // =====================================================================
        // ADMIN (callers must already be authorised as Admin)
        // =====================================================================

        public async Task<(List<(SalonClaim Claim, PublicSalon Listing)> Items, int Total)> ListAsync(
            SalonClaimStatus? status, int page, int pageSize)
        {
            await ExpireStaleAsync();
            var query = _context.SalonClaims.AsNoTracking().AsQueryable();
            if (status != null) query = query.Where(c => c.Status == status);

            var total = await query.CountAsync();
            var claims = await query.OrderByDescending(c => c.CreatedAt)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
            return (await WithListingsAsync(claims), total);
        }

        public async Task<(SalonClaim Claim, PublicSalon Listing, List<SalonClaimAudit> History)> GetAsync(Guid claimId)
        {
            await ExpireStaleAsync();
            var claim = await _context.SalonClaims.AsNoTracking().FirstOrDefaultAsync(c => c.Id == claimId) ?? throw NotFound();
            var listing = await _context.PublicSalons.AsNoTracking().FirstOrDefaultAsync(p => p.Id == claim.PublicSalonId)
                          ?? MissingListing(claim);
            var history = await _context.SalonClaimAudits.AsNoTracking()
                .Where(a => a.ClaimId == claimId).OrderBy(a => a.CreatedAt).ToListAsync();
            return (claim, listing, history);
        }

        public async Task VerifyAsync(Guid adminId, Guid claimId, ClaimVerificationMethod method, string? code, string? note)
        {
            await ExpireStaleAsync();
            await using var transaction = await LockClaimAsync(claimId);
            var claim = await _context.SalonClaims.FirstOrDefaultAsync(c => c.Id == claimId) ?? throw NotFound();
            EnsurePending(claim);
            note = Optional(note, 500);

            if (claim.VerificationMethod != ClaimVerificationMethod.None)
                throw new AppException("CLAIM_ALREADY_VERIFIED", "This claim has already been verified.", 409);

            if (method == ClaimVerificationMethod.BusinessPhoneCall)
            {
                // The call only proves something if it goes to a number the claimant did not give us.
                if (!await _context.PublicSalons.AnyAsync(
                        p => p.Id == claim.PublicSalonId && p.Phone != null && p.Phone != ""))
                    throw new AppException("LISTING_HAS_NO_PHONE",
                        "This listing has no published number. Verify with documents or in person.", 409);

                if (claim.VerificationAttempts >= MaxCodeAttempts)
                    throw new AppException("CODE_ATTEMPTS_EXCEEDED",
                        "Too many wrong codes. Verify with documents or in person instead.", 409);

                var given = HashCode(claim.Id, code?.Trim() ?? "");
                if (!CryptographicOperations.FixedTimeEquals(
                        Encoding.ASCII.GetBytes(given), Encoding.ASCII.GetBytes(claim.VerificationCodeHash)))
                {
                    claim.VerificationAttempts++;
                    Audit(claim, adminId, "CodeMismatch", null);
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync(); // the failed attempt must count
                    throw new AppException("CODE_INVALID", "The verification code is not correct.");
                }
            }
            else if (method is ClaimVerificationMethod.Documents or ClaimVerificationMethod.InPerson)
            {
                if (note == null)
                    throw new AppException("NOTE_REQUIRED", "Describe what you checked before marking the claim as verified.");
            }
            else
            {
                throw Invalid();
            }

            claim.VerificationMethod = method;
            claim.VerifiedAt = DateTime.UtcNow;
            claim.VerifiedByUserId = adminId;
            Audit(claim, adminId, "Verified", $"{method}. {note}".Trim());
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        /// <summary>Makes the claimant the owner of a new salon for the listing. All or nothing.</summary>
        public async Task<SalonClaim> ApproveAsync(Guid adminId, Guid claimId, string? note)
        {
            await ExpireStaleAsync();
            await using var transaction = await LockClaimAsync(claimId);

            var claim = await _context.SalonClaims.FirstOrDefaultAsync(c => c.Id == claimId) ?? throw NotFound();
            EnsurePending(claim);
            if (claim.VerificationMethod == ClaimVerificationMethod.None)
                throw new AppException("CLAIM_NOT_VERIFIED", "Verify the claimant before approving the claim.", 409);

            // Re-checked now: the account may have changed since the claim was submitted.
            var user = await EnsureEligibleAsync(claim.ClaimantUserId);
            var listing = await _context.PublicSalons.AsNoTracking().FirstOrDefaultAsync(p => p.Id == claim.PublicSalonId)
                          ?? throw new AppException("LISTING_NOT_FOUND", "This salon listing was not found.", 404);
            if (await _context.Salons.AnyAsync(s => s.PublicSalonId == listing.Id))
                throw AlreadyClaimed();

            var now = DateTime.UtcNow;
            var phone = Truncate(listing.Phone, 30) ?? claim.ClaimantPhone;
            var salon = new Salon
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                PublicSalonId = listing.Id,
                SalonName = Truncate(listing.Name, 200) ?? claim.BusinessName,
                SalonNameAr = Truncate(listing.NameAr, 200),
                ContactPhone = phone,
                ContactEmail = user.Email,
                IsVerified = true, // the admin has just checked this owner
                CreatedAt = now,
                UpdatedAt = now
            };
            var branch = SalonDefaults.MainBranch(salon, claim.City ?? Truncate(listing.City, 100), Truncate(listing.Address, 200), phone, now);
            branch.Latitude = listing.Lat;
            branch.Longitude = listing.Lng;
            salon.Branches.Add(branch);
            _context.Salons.Add(salon);

            user.Role = UserRole.Salon; // also ends the claimant's older sessions: they sign in again as an owner
            user.UpdatedAt = now;

            claim.Status = SalonClaimStatus.Approved;
            claim.SalonId = salon.Id;
            claim.DecidedAt = now;
            claim.DecidedByUserId = adminId;
            claim.DecisionReason = Optional(note, 500);
            Audit(claim, adminId, "Approved", $"Salon {salon.Id} created; role Customer -> Salon.");

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                throw new AppException("CLAIM_CONFLICT",
                    "The listing or the account already has a salon.", 409);
            }

            await transaction.CommitAsync();
            return claim;
        }

        public async Task<SalonClaim> RejectAsync(Guid adminId, Guid claimId, string? reason)
        {
            await ExpireStaleAsync();
            await using var transaction = await LockClaimAsync(claimId);
            var claim = await _context.SalonClaims.FirstOrDefaultAsync(c => c.Id == claimId) ?? throw NotFound();
            EnsurePending(claim);
            var text = Optional(reason, 500)
                       ?? throw new AppException("REASON_REQUIRED", "Give a reason for rejecting the claim.");

            claim.Status = SalonClaimStatus.Rejected;
            claim.DecidedAt = DateTime.UtcNow;
            claim.DecidedByUserId = adminId;
            claim.DecisionReason = text;
            Audit(claim, adminId, "Rejected", text);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return claim;
        }

        // =====================================================================
        // HELPERS
        // =====================================================================

        /// <summary>Changes to one claim happen one at a time: the second caller sees the first one's result.</summary>
        private async Task<IDbContextTransaction> LockClaimAsync(Guid claimId)
        {
            var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                await BookingLock.AcquireAsync(_context, $"zayna:claim:{claimId:N}",
                    new AppException("CONCURRENT_UPDATE", "This claim is being changed. Please try again.", 409));
                return transaction;
            }
            catch
            {
                await transaction.DisposeAsync();
                throw;
            }
        }

        private async Task<User> EnsureEligibleAsync(Guid userId)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null || !user.IsActive || user.Role != UserRole.Customer)
                throw new AppException("CLAIM_NOT_ALLOWED", "This account cannot claim a salon.", 403);
            if (string.IsNullOrWhiteSpace(user.Email) || !user.IsEmailVerified)
                throw new AppException("EMAIL_NOT_VERIFIED", "Verify your email address before claiming a salon.", 403);
            if (await _context.Salons.AnyAsync(s => s.UserId == userId))
                throw new AppException("SALON_EXISTS", "This account already has a salon.", 409);
            return user;
        }

        /// <summary>Pending claims past their date are closed, which frees the listing for others.</summary>
        private async Task ExpireStaleAsync()
        {
            var now = DateTime.UtcNow;
            var stale = await _context.SalonClaims
                .Where(c => c.Status == SalonClaimStatus.Pending && c.ExpiresAt <= now)
                .Take(100)
                .ToListAsync();
            if (stale.Count == 0) return;

            foreach (var claim in stale)
            {
                claim.Status = SalonClaimStatus.Expired;
                claim.DecidedAt = now;
                Audit(claim, null, "Expired", null);
            }

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                // Another request closed or decided them first.
                _context.ChangeTracker.Clear();
            }
        }

        private async Task<List<(SalonClaim, PublicSalon)>> WithListingsAsync(List<SalonClaim> claims)
        {
            var ids = claims.Select(c => c.PublicSalonId).Distinct().ToList();
            var listings = await _context.PublicSalons.AsNoTracking()
                .Where(p => ids.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);
            return claims.Select(c => (c, listings.GetValueOrDefault(c.PublicSalonId) ?? MissingListing(c))).ToList();
        }

        private static PublicSalon MissingListing(SalonClaim claim) => new() { Id = claim.PublicSalonId };

        private void Audit(SalonClaim claim, Guid? actorId, string action, string? details) =>
            _context.SalonClaimAudits.Add(new SalonClaimAudit
            {
                ClaimId = claim.Id,
                ActorUserId = actorId,
                Action = action,
                Details = details,
                CreatedAt = DateTime.UtcNow
            });

        private static string HashCode(Guid claimId, string code) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{claimId:N}:{code}")));

        private static void EnsurePending(SalonClaim claim)
        {
            // The date is checked here too: closing expired claims works in batches.
            if (claim.Status != SalonClaimStatus.Pending || claim.ExpiresAt <= DateTime.UtcNow)
                throw new AppException("CLAIM_NOT_PENDING", "This claim has already been closed.", 409);
        }

        private static string Required(string? value, int min, int max)
        {
            var text = value?.Trim() ?? "";
            return text.Length >= min && text.Length <= max ? text : throw Invalid();
        }

        private static string? Optional(string? value, int max)
        {
            var text = value?.Trim();
            if (string.IsNullOrEmpty(text)) return null;
            return text.Length <= max ? text : throw Invalid();
        }

        private static string? Truncate(string? value, int max)
        {
            var text = value?.Trim();
            if (string.IsNullOrEmpty(text)) return null;
            return text.Length <= max ? text : text[..max];
        }

        private static AppException Invalid() =>
            new("VALIDATION_FAILED", "Some fields are missing or not valid.");
        private static AppException NotFound() => new("CLAIM_NOT_FOUND", "Claim not found.", 404);
        private static AppException AlreadyClaimed() =>
            new("LISTING_ALREADY_CLAIMED", "This salon already has an owner.", 409);
        private static AppException ListingHasClaim() =>
            new("CLAIM_ALREADY_ACTIVE", "A claim for this salon is already being reviewed.", 409);
        private static AppException UserHasClaim() =>
            new("YOU_HAVE_ACTIVE_CLAIM", "You already have a claim being reviewed.", 409);
    }
}
