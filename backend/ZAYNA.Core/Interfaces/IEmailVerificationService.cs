namespace Zayna.Core.Interfaces
{
    public interface IEmailVerificationService
    {
        /// <summary>
        /// Emails a verification link to the user's address. Does nothing when the user is unknown, disabled, has no email,
        /// is already verified, or has asked too often (3 per hour). Never reveals which of these applied.
        /// </summary>
        Task SendAsync(Guid userId);

        /// <summary>Marks the email verified when the token is valid for the user's CURRENT address. Throws AppException(VERIFY_TOKEN_INVALID) otherwise.</summary>
        Task VerifyAsync(string? token);

        /// <summary>
        /// False only when verification is required (Auth:RequireVerifiedEmailToBook, default true), the user has an email
        /// address and it is not verified. Phone-only legacy accounts (no email) and Google accounts are never blocked.
        /// </summary>
        Task<bool> IsVerifiedOrNotRequiredAsync(Guid userId);
    }
}
