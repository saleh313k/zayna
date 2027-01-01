// ZAYNA.API/Controllers/BranchController.cs
using Zayna.API.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ZAYNA.Core.Entities;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.API.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    [LegacyEndpoint]
    public class BranchController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public BranchController(ApplicationDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Get branch details with working hours
        /// </summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetBranch(Guid id)
        {
            // Projected (no entity graph): the salon's owner id and private fields never leave the server.
            var branch = await _context.Branches.AsNoTracking()
                .Where(b => b.Id == id)
                .Select(b => new
                {
                    b.Id, b.SalonId, b.BranchName, b.BranchNameAr, b.AddressLine, b.City, b.Region, b.PostalCode,
                    b.Latitude, b.Longitude, b.PhoneNumber, b.IsActive,
                    WorkingHours = b.WorkingHours
                        .Select(w => new { w.Id, w.BranchId, w.DayOfWeek, w.OpenTime, w.CloseTime, w.IsClosed })
                        .ToList(),
                    Salon = new { b.Salon.Id, b.Salon.SalonName, b.Salon.SalonNameAr, b.Salon.IsVerified }
                })
                .FirstOrDefaultAsync();

            // An unapproved or suspended salon's branches are visible only to its owner and admins.
            if (branch == null || (!branch.Salon.IsVerified && !await CanManageSalonAsync(branch.SalonId)))
                return NotFound(new { success = false, message = "Branch not found" });

            return Ok(new { success = true, branch });
        }

        /// <summary>
        /// Update branch working hours
        /// </summary>
        [Authorize(Roles = "Salon,Admin")]
        [HttpPut("{branchId}/working-hours")]
        public async Task<IActionResult> UpdateWorkingHours(Guid branchId, [FromBody] List<WorkingHoursRequest> workingHours)
        {
            var branch = await _context.Branches
                .Include(b => b.WorkingHours)
                .Include(b => b.Salon)
                .FirstOrDefaultAsync(b => b.Id == branchId);

            if (branch == null)
                return NotFound(new { success = false, message = "Branch not found" });
            if (!await CanManageSalonAsync(branch.SalonId))
                return Forbid();
            if (workingHours == null || workingHours.Count > 7 ||
                workingHours.Any(wh => !Enum.IsDefined(wh.DayOfWeek)) ||
                workingHours.Select(wh => wh.DayOfWeek).Distinct().Count() != workingHours.Count ||
                workingHours.Any(wh =>
                wh.OpenTime < TimeSpan.Zero || wh.CloseTime > new TimeSpan(23, 59, 0) ||
                (!wh.IsClosed && wh.CloseTime <= wh.OpenTime)))
                return BadRequest(new { success = false, message = "Working hours are invalid." });

            // Remove existing working hours
            _context.BranchWorkingHours.RemoveRange(branch.WorkingHours);

            // Add new working hours
            foreach (var wh in workingHours)
            {
                branch.WorkingHours.Add(new BranchWorkingHours
                {
                    BranchId = branchId,
                    DayOfWeek = wh.DayOfWeek,
                    OpenTime = wh.OpenTime,
                    CloseTime = wh.CloseTime,
                    IsClosed = wh.IsClosed
                });
            }

            await _context.SaveChangesAsync();

            return Ok(new { success = true, message = "Working hours updated successfully" });
        }

        /// <summary>
        /// Get nearby branches
        /// </summary>
        [AllowAnonymous]
        [HttpGet("nearby")]
        public async Task<IActionResult> GetNearbyBranches([FromQuery] double latitude, [FromQuery] double longitude, [FromQuery] int radiusKm = 10)
        {
            // Simple distance calculation (for production, use proper geospatial queries)
            var branches = await _context.Branches
                .Include(b => b.Salon)
                .Where(b => b.IsActive && b.Salon.IsVerified && b.Latitude.HasValue && b.Longitude.HasValue)
                .ToListAsync();

            var nearbyBranches = branches
                .Select(b => new
                {
                    b.Id,
                    b.BranchName,
                    b.BranchNameAr,
                    b.AddressLine,
                    b.City,
                    b.PhoneNumber,
                    b.Latitude,
                    b.Longitude,
                    Salon = new
                    {
                        b.Salon.SalonName,
                        b.Salon.SalonNameAr,
                        b.Salon.Rating
                    },
                    Distance = CalculateDistance(latitude, longitude, b.Latitude.GetValueOrDefault(), b.Longitude.GetValueOrDefault())
                })
                .Where(b => b.Distance <= radiusKm)
                .OrderBy(b => b.Distance)
                .ToList();

            return Ok(new { success = true, branches = nearbyBranches });
        }

        private async Task<bool> CanManageSalonAsync(Guid salonId)
        {
            if (User.IsInRole("Admin"))
                return await _context.Salons.AnyAsync(s => s.Id == salonId);

            var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            return Guid.TryParse(userIdValue, out var userId) &&
                   await _context.Salons.AnyAsync(s => s.Id == salonId && s.UserId == userId);
        }

        private double CalculateDistance(double lat1, double lon1, double lat2, double lon2)
        {
            // Haversine formula
            var R = 6371; // Radius of the Earth in km
            var dLat = DegreesToRadians((double)(lat2 - lat1));
            var dLon = DegreesToRadians((double)(lon2 - lon1));
            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                    Math.Cos(DegreesToRadians((double)lat1)) * Math.Cos(DegreesToRadians((double)lat2)) *
                    Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
            return R * c;
        }

        private double DegreesToRadians(double degrees)
        {
            return degrees * Math.PI / 180;
        }
    }

    public record WorkingHoursRequest(DayOfWeek DayOfWeek, TimeSpan OpenTime, TimeSpan CloseTime, bool IsClosed);
}
