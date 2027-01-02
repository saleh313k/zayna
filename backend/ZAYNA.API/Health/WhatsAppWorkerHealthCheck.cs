using Microsoft.Extensions.Diagnostics.HealthChecks;
using ZAYNA.Infrastructure.WhatsApp;

namespace ZAYNA.API.Health
{
    /// <summary>
    /// /health/whatsapp: is the message-processing loop still turning? Kept out of /health/ready on purpose, so a
    /// stuck assistant alerts a monitor without taking the booking website down.
    /// </summary>
    public class WhatsAppWorkerHealthCheck : IHealthCheck
    {
        public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
            Task.FromResult(DateTime.UtcNow - WhatsAppWorker.LastCycleUtc < TimeSpan.FromMinutes(10)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("WhatsApp processing has stalled."));
    }
}
