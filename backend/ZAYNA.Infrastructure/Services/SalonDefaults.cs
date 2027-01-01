namespace ZAYNA.Infrastructure.Services
{
    /// <summary>The main branch every new salon starts with (registration and approved claims).</summary>
    public static class SalonDefaults
    {
        public static Branch MainBranch(Salon salon, string? city, string? address, string? phone, DateTime now)
        {
            var branch = new Branch
            {
                Salon = salon,
                BranchName = "Main Branch",
                BranchNameAr = "الفرع الرئيسي",
                AddressLine = address,
                City = city,
                PhoneNumber = phone,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            // 09:00-21:00, Friday closed; the owner can change these.
            for (var day = 0; day <= 6; day++)
            {
                branch.WorkingHours.Add(new BranchWorkingHours
                {
                    DayOfWeek = (System.DayOfWeek)day,
                    OpenTime = TimeSpan.FromHours(9),
                    CloseTime = TimeSpan.FromHours(21),
                    IsClosed = day == 5
                });
            }

            return branch;
        }
    }
}
