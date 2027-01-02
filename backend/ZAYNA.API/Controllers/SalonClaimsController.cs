using System.Security.Claims;
using Core.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Zayna.API.Localization;
using ZAYNA.Core.Entities;
using ZAYNA.Core.Interfaces;
using ZAYNA.Infrastructure.Services;

namespace Zayna.API.Controllers
{
    /// <summary>Claiming a public directory listing (claimant side). The claimant is always the signed-in user.</summary>
    [ApiController]
    [Route("api")]
    public class SalonClaimsController : ControllerBase
    {
        private readonly SalonClaimService _claims;

        public SalonClaimsController(SalonClaimService claims) => _claims = claims;

        [AllowAnonymous]
        [HttpGet("publicsalons/{id:guid}/claim-status")]
        public async Task<IActionResult> Status(Guid id)
        {
            var (claimed, pending) = await _claims.GetListingStateAsync(id);
            return Ok(new { success = true, claimed, pending, claimable = !claimed && !pending });
        }

        [Authorize(Roles = "Customer")]
        [EnableRateLimiting("auth")]
        [HttpPost("publicsalons/{id:guid}/claims")]
        public async Task<IActionResult> Submit(Guid id, [FromBody] SubmitClaimRequest request)
        {
            var result = await _claims.SubmitAsync(CurrentUserId(), id, new SubmitClaimInput(
                request.Name, request.Phone, request.BusinessName, request.City, request.Note));

            return StatusCode(StatusCodes.Status201Created, new
            {
                success = true,
                claimId = result.Claim.Id,
                status = result.Claim.Status.ToString(),
                verificationCode = result.VerificationCode,
                expiresAt = result.Claim.ExpiresAt,
                message = ApiMessages.Text(Request, "CLAIM_SUBMITTED",
                    "Your claim was received. Keep the verification code: we will call the salon's published number and ask for it.")
            });
        }

        [Authorize]
        [HttpGet("claims/mine")]
        public async Task<IActionResult> Mine()
        {
            var items = await _claims.GetMineAsync(CurrentUserId());
            return Ok(new { success = true, claims = items.Select(i => ClaimView.Summary(i.Claim, i.Listing)) });
        }

        [Authorize]
        [HttpPost("claims/{id:guid}/cancel")]
        public async Task<IActionResult> Cancel(Guid id)
        {
            await _claims.CancelAsync(CurrentUserId(), id);
            return Ok(new { success = true, message = ApiMessages.Text(Request, "CLAIM_CANCELLED", "The claim was cancelled.") });
        }

        private Guid CurrentUserId() => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    }

    /// <summary>Claim review. Every endpoint requires the Admin role.</summary>
    [Authorize(Roles = "Admin")]
    [ApiController]
    [Route("api/admin/claims")]
    public class AdminClaimsController : ControllerBase
    {
        private readonly SalonClaimService _claims;
        private readonly INotificationService _notifications;
        private readonly ILogger<AdminClaimsController> _logger;

        public AdminClaimsController(
            SalonClaimService claims, INotificationService notifications, ILogger<AdminClaimsController> logger)
        {
            _claims = claims;
            _notifications = notifications;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> List([FromQuery] SalonClaimStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            page = Math.Clamp(page, 1, 10_000);
            pageSize = Math.Clamp(pageSize, 1, 50);
            var (items, total) = await _claims.ListAsync(status, page, pageSize);
            return Ok(new { success = true, claims = items.Select(i => ClaimView.Summary(i.Claim, i.Listing, forAdmin: true)), total, page, pageSize });
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> Get(Guid id)
        {
            var (claim, listing, history) = await _claims.GetAsync(id);
            return Ok(new
            {
                success = true,
                claim = ClaimView.Summary(claim, listing, forAdmin: true),
                verificationAttempts = claim.VerificationAttempts,
                history = history.Select(h => new { h.Action, h.ActorUserId, h.Details, h.CreatedAt })
            });
        }

        [HttpPost("{id:guid}/verify")]
        public async Task<IActionResult> Verify(Guid id, [FromBody] VerifyClaimRequest request)
        {
            if (!Enum.TryParse<ClaimVerificationMethod>(request.Method, ignoreCase: true, out var method) ||
                !Enum.IsDefined(method))
                method = ClaimVerificationMethod.None; // rejected by the service as not valid

            await _claims.VerifyAsync(CurrentUserId(), id, method, request.Code, request.Note);
            return Ok(new { success = true, message = ApiMessages.Text(Request, "CLAIM_VERIFIED", "The claimant is verified.") });
        }

        [HttpPost("{id:guid}/approve")]
        public async Task<IActionResult> Approve(Guid id, [FromBody] DecideClaimRequest? request)
        {
            var claim = await _claims.ApproveAsync(CurrentUserId(), id, request?.Reason);
            await NotifyAsync(claim, approved: true);
            return Ok(new
            {
                success = true,
                salonId = claim.SalonId,
                message = ApiMessages.Text(Request, "CLAIM_APPROVED", "The claim was approved.")
            });
        }

        [HttpPost("{id:guid}/reject")]
        public async Task<IActionResult> Reject(Guid id, [FromBody] DecideClaimRequest request)
        {
            var claim = await _claims.RejectAsync(CurrentUserId(), id, request.Reason);
            await NotifyAsync(claim, approved: false);
            return Ok(new { success = true, message = ApiMessages.Text(Request, "CLAIM_REJECTED", "The claim was rejected.") });
        }

        // Best-effort: the decision is saved and must not be reported as failed because a message could not be sent.
        private async Task NotifyAsync(SalonClaim claim, bool approved)
        {
            try
            {
                await _notifications.SendClaimDecisionAsync(
                    claim.ClaimantUserId, claim.BusinessName, approved, claim.DecisionReason);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Claim decision notice failed for claim {ClaimId}", claim.Id);
            }
        }

        private Guid CurrentUserId() => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    }

    // All fields nullable: the service validates them and answers with a localised code.
    public record SubmitClaimRequest(string? Name, string? Phone, string? BusinessName, string? City, string? Note);
    public record VerifyClaimRequest(string? Method, string? Code, string? Note);
    public record DecideClaimRequest(string? Reason);

    internal static class ClaimView
    {
        /// <summary>Never includes the verification code hash.</summary>
        public static object Summary(SalonClaim c, PublicSalon listing, bool forAdmin = false) => new
        {
            id = c.Id,
            publicSalonId = c.PublicSalonId,
            listingName = listing.Name,
            // Anyone can file a claim, so only admins (who make the call) get the listing's number.
            listingPhone = forAdmin ? listing.Phone : null,
            listingAddress = listing.Address,
            claimantName = c.ClaimantName,
            claimantPhone = c.ClaimantPhone,
            businessName = c.BusinessName,
            city = c.City,
            note = c.Note,
            status = c.Status.ToString(),
            verificationStatus = c.VerificationMethod == ClaimVerificationMethod.None ? "Unverified" : "Verified",
            verificationMethod = c.VerificationMethod.ToString(),
            decisionReason = c.DecisionReason,
            salonId = c.SalonId,
            createdAt = c.CreatedAt,
            expiresAt = c.ExpiresAt,
            decidedAt = c.DecidedAt
        };
    }
}
