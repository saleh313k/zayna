namespace ZAYNA.Infrastructure.Services
{
    /// <summary>The public address of the web app, used to build links in emails.</summary>
    public static class PublicUrl
    {
        /// <summary>
        /// App:PublicUrl, otherwise the first entry of Cors:AllowedOrigins (the frontend's own origin). Returns only the
        /// scheme + host (+ port) of an absolute http(s) URL, or null when nothing usable is configured.
        /// </summary>
        public static string? Resolve(IConfiguration configuration)
        {
            var candidate = configuration["App:PublicUrl"];
            if (string.IsNullOrWhiteSpace(candidate))
            {
                candidate = (configuration["Cors:AllowedOrigins"] ?? string.Empty)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .FirstOrDefault();
            }

            if (string.IsNullOrWhiteSpace(candidate)) return null;
            if (!Uri.TryCreate(candidate.Trim(), UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                return null;

            return uri.GetLeftPart(UriPartial.Authority);
        }
    }
}
