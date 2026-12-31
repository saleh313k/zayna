using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Zayna.Core.Exceptions;
using Zayna.Core.Interfaces;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.Infrastructure.Services
{
    /// <summary>Email verification for email + password accounts (Google accounts arrive already verified).</summary>
    public class EmailVerificationService : IEmailVerificationService
    {
        private const int MaxRequestsPerHour = 3;

        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly IMemoryCache _cache;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IHostEnvironment _environment;
        private readonly ILogger<EmailVerificationService> _logger;
        private readonly byte[] _key;

        private sealed record Throttle(DateTimeOffset WindowStart, int Count);

        public EmailVerificationService(
            ApplicationDbContext context,
            IConfiguration configuration,
            IMemoryCache cache,
            IServiceScopeFactory scopeFactory,
            IHostEnvironment environment,
            ILogger<EmailVerificationService> logger)
        {
            _context = context;
            _configuration = configuration;
            _cache = cache;
            _scopeFactory = scopeFactory;
            _environment = environment;
            _logger = logger;
            _key = EmailVerificationTokens.DeriveKey(configuration["JwtSettings:SecretKey"] ?? string.Empty);
        }

        public async Task SendAsync(Guid userId)
        {
            if (IsThrottled(userId)) return;

            var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null || !user.IsActive || user.IsEmailVerified || string.IsNullOrWhiteSpace(user.Email)) return;

            var baseUrl = PublicUrl.Resolve(_configuration);
            if (baseUrl == null)
            {
                _logger.LogWarning("Verification email not sent: set App:PublicUrl (or Cors:AllowedOrigins) to the public site URL.");
                return;
            }

            var hours = GetTokenHours();
            var token = EmailVerificationTokens.Create(_key, user.Id, DateTime.UtcNow.AddHours(hours), user.Email);
            // In the URL fragment: never sent to a server or in a Referer header.
            var link = baseUrl + "/verify-email#token=" + token;

            if (_environment.IsDevelopment())
                _logger.LogInformation("DEV ONLY - email verification link for {Email}: {Link}", user.Email, link);

            Dispatch(user.Email, EmailTemplates.VerifyEmail(user.FullName, link, hours));
        }

        public async Task VerifyAsync(string? token)
        {
            var invalid = new AppException("VERIFY_TOKEN_INVALID",
                "This verification link is invalid or has expired. Sign in and ask for a new one.");

            if (!EmailVerificationTokens.TryReadUserId(token, out var userId)) throw invalid;

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null || !user.IsActive || string.IsNullOrWhiteSpace(user.Email)) throw invalid;
            if (!EmailVerificationTokens.IsValid(_key, token, user.Email, DateTime.UtcNow)) throw invalid;

            if (!user.IsEmailVerified)
            {
                user.IsEmailVerified = true;
                user.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }
        }

        public async Task<bool> IsVerifiedOrNotRequiredAsync(Guid userId)
        {
            if (!bool.TryParse(_configuration["Auth:RequireVerifiedEmailToBook"], out var required)) required = true;
            if (!required) return true;

            var info = await _context.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.Email, u.IsEmailVerified })
                .FirstOrDefaultAsync();

            if (info == null) return false;
            return string.IsNullOrWhiteSpace(info.Email) || info.IsEmailVerified;
        }

        private bool IsThrottled(Guid userId)
        {
            var key = $"emailverify-req:{userId:N}";
            var now = DateTimeOffset.UtcNow;
            var entry = _cache.TryGetValue(key, out Throttle? existing) && existing != null ? existing : new Throttle(now, 0);
            if (entry.Count >= MaxRequestsPerHour) return true;

            _cache.Set(key, entry with { Count = entry.Count + 1 }, entry.WindowStart.AddHours(1));
            return false;
        }

        private int GetTokenHours()
        {
            if (!int.TryParse(_configuration["Auth:VerifyTokenHours"], out var hours)) hours = 48;
            return Math.Clamp(hours, 1, 24 * 7);
        }

        // Background send with a fresh DI scope (the request's scope ends when the response is sent).
        private void Dispatch(string to, EmailTemplates.EmailContent content)
        {
            var scopeFactory = _scopeFactory;
            var logger = _logger;
            _ = Task.Run(async () =>
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var email = scope.ServiceProvider.GetRequiredService<IEmailService>();
                    if (!await EmailRetryPolicy.SendWithRetryAsync(
                            () => email.SendEmailAsync(to, content.Subject, content.Html),
                            TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(60)))
                        logger.LogError("An account email could not be delivered after 3 attempts.");
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Sending the verification email failed.");
                }
            });
        }
    }
}
