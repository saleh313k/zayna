// ZAYNA.API/Controllers/AuthController.cs
using Zayna.API.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using Zayna.Core.DTOs;
using Zayna.Core.Interfaces;
using ZAYNA.Core.Enums;

namespace Zayna.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;
        private readonly IOtpService _otpService;
        private readonly IPasswordService _passwordService;
        private readonly IEmailVerificationService _emailVerification;
        private readonly ILogger<AuthController> _logger;

        public AuthController(
            IAuthService authService,
            IOtpService otpService,
            IPasswordService passwordService,
            IEmailVerificationService emailVerification,
            ILogger<AuthController> logger)
        {
            _authService = authService;
            _otpService = otpService;
            _passwordService = passwordService;
            _emailVerification = emailVerification;
            _logger = logger;
        }

        /// <summary>
        /// Send a one-time verification code to the supplied phone number.
        /// </summary>
        [EnableRateLimiting("auth")]
        [LegacyEndpoint]
        [HttpPost("send-otp")]
        public async Task<IActionResult> SendOtp([FromBody] SendOtpDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.PhoneNumber) ||
                !Enum.IsDefined(typeof(OTPPurpose), dto.Purpose) ||
                !Enum.IsDefined(typeof(UserLanguage), dto.UserLanguage))
            {
                return BadRequest(new { message = "A valid phone number, purpose, and language are required." });
            }

            var sent = await _otpService.SendOtpAsync(
                dto.PhoneNumber,
                dto.Purpose,
                dto.UserLanguage);

            if (!sent)
            {
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new { message = "Unable to send verification code. Please try again later." });
            }

            return Ok(new { message = "OTP sent successfully" });
        }

        /// <summary>
        /// Verify and consume a one-time code for its specified purpose.
        /// Registration and login endpoints verify their own codes as part of the operation.
        /// </summary>
        [EnableRateLimiting("auth")]
        [LegacyEndpoint]
        [HttpPost("verify-otp")]
        public async Task<IActionResult> VerifyOtp([FromBody] VerifyOtpDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.PhoneNumber) ||
                string.IsNullOrWhiteSpace(dto.Code) ||
                !Enum.IsDefined(typeof(OTPPurpose), dto.Purpose))
            {
                return BadRequest(new { message = "A valid phone number, code, and purpose are required." });
            }

            var valid = await _otpService.VerifyOtpAsync(
                dto.PhoneNumber,
                dto.Code,
                dto.Purpose,
                UserLanguage.English);

            if (!valid)
            {
                return BadRequest(new { message = "Invalid or expired OTP" });
            }

            return Ok(new { message = "OTP verified successfully" });
        }

        /// <summary>
        /// Register a new user. AuthService verifies and consumes the registration OTP.
        /// </summary>
        [EnableRateLimiting("auth")]
        [LegacyEndpoint]
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterDto dto)
        {
            var response = await _authService.RegisterAsync(dto);
            return Ok(response);
        }

        /// <summary>
        /// Log in with phone number and OTP. AuthService verifies and consumes the login OTP.
        /// </summary>
        [EnableRateLimiting("auth")]
        [LegacyEndpoint]
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto dto)
        {
            var response = await _authService.LoginWithPhoneAsync(
                dto.PhoneNumber,
                dto.OtpCode,
                dto.UserLanguage);

            return Ok(response);
        }

        /// <summary>
        /// Sign in (or sign up as a Customer) with a Google ID token. The token is verified server-side.
        /// </summary>
        [EnableRateLimiting("auth")]
        [HttpPost("google")]
        public async Task<IActionResult> GoogleLogin([FromBody] GoogleLoginDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.IdToken))
                return BadRequest(new { success = false, message = "A Google ID token is required." });

            var response = await _authService.LoginWithGoogleAsync(dto);
            return Ok(response);
        }

        /// <summary>Create a Customer account with email and password.</summary>
        [EnableRateLimiting("auth")]
        [HttpPost("register-email")]
        public async Task<IActionResult> RegisterWithEmail([FromBody] EmailRegisterDto dto)
        {
            var response = await _authService.RegisterWithEmailAsync(dto);

            // Ask the new user to prove they own the address. Best-effort: a failure here must not undo the registration.
            try
            {
                await _emailVerification.SendAsync(response.UserId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not send the verification email for user {UserId}", response.UserId);
            }

            return Ok(response);
        }

        /// <summary>Sign in with email and password.</summary>
        [EnableRateLimiting("auth")]
        [HttpPost("login-email")]
        public async Task<IActionResult> LoginWithEmail([FromBody] EmailLoginDto dto)
        {
            var response = await _authService.LoginWithEmailAsync(dto);
            return Ok(response);
        }

        /// <summary>
        /// Upgrade the signed-in Customer to a Salon owner. The salon stays hidden from the public
        /// until an admin approves it. Returns a fresh token carrying the Salon role.
        /// </summary>
        /// <summary>Confirms an email address using the token from the verification email.</summary>
        [EnableRateLimiting("auth")]
        [HttpPost("verify-email")]
        public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailDto dto)
        {
            await _emailVerification.VerifyAsync(dto?.Token);
            return Ok(new { success = true, message = "Your email address is verified." });
        }

        /// <summary>Sends a new verification email to the signed-in user (limited to 3 per hour).</summary>
        [Authorize]
        [EnableRateLimiting("auth")]
        [HttpPost("resend-verification")]
        public async Task<IActionResult> ResendVerification()
        {
            var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            if (!Guid.TryParse(value, out var userId))
                return Unauthorized();

            await _emailVerification.SendAsync(userId);
            return Ok(new { success = true, message = "If your email is not verified yet, we have sent you a new link." });
        }

        /// <summary>
        /// Starts a password reset. Always answers 200 with the same message, whether or not the address has an account,
        /// so it cannot be used to discover which emails are registered.
        /// </summary>
        [EnableRateLimiting("auth")]
        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordDto dto)
        {
            await _passwordService.RequestResetAsync(dto?.Email);
            return Ok(new { success = true, message = "If an account exists for this email, a reset link has been sent." });
        }

        /// <summary>Completes a password reset using the token from the emailed link.</summary>
        [EnableRateLimiting("auth")]
        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto dto)
        {
            await _passwordService.ResetAsync(dto?.Token, dto?.NewPassword);
            return Ok(new { success = true, message = "Your password has been changed. You can now sign in." });
        }

        /// <summary>Changes the password of the signed-in user (requires the current password).</summary>
        [Authorize]
        [EnableRateLimiting("auth")]
        [HttpPost("change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto)
        {
            var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            if (!Guid.TryParse(value, out var userId))
                return Unauthorized();

            await _passwordService.ChangeAsync(userId, dto?.CurrentPassword, dto?.NewPassword);

            // Every older session just ended (the password hash changed). Give THIS browser a fresh token so the person
            // who changed their password stays signed in; any other session, including a stolen one, is signed out.
            var token = await _authService.GenerateTokenAsync(userId);
            return Ok(new { success = true, message = "Your password has been changed.", token });
        }

        [Authorize(Roles = "Customer")]
        [HttpPost("register-salon")]
        public async Task<IActionResult> RegisterSalon([FromBody] RegisterSalonDto dto)
        {
            var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            if (!Guid.TryParse(value, out var userId))
                return Unauthorized();

            var response = await _authService.RegisterSalonAsync(userId, dto);
            return Ok(response);
        }
    }
}
