using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Zayna.API.Filters
{
    /// <summary>
    /// An endpoint the ZAYNA web app no longer calls (replaced by /api/owner, /api/catalog and email/Google sign-in).
    /// It answers 404 unless "Api:EnableLegacyEndpoints" is true, which restores it for an old integration.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class LegacyEndpointAttribute : Attribute, IResourceFilter
    {
        public const string SettingName = "Api:EnableLegacyEndpoints";

        public void OnResourceExecuting(ResourceExecutingContext context)
        {
            var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
            if (!string.Equals(configuration[SettingName], "true", StringComparison.OrdinalIgnoreCase))
                context.Result = new NotFoundResult();
        }

        public void OnResourceExecuted(ResourceExecutedContext context) { }
    }
}
