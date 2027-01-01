using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Zayna.Core.Interfaces;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.Infrastructure.Services
{
    public class EmailOutboxWorker : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<EmailOutboxWorker> _logger;

        public EmailOutboxWorker(IServiceScopeFactory scopeFactory, ILogger<EmailOutboxWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(Interval, stoppingToken);

                    using var scope = _scopeFactory.CreateScope();
                    await EmailOutboxProcessor.ProcessDueAsync(
                        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
                        scope.ServiceProvider.GetRequiredService<IEmailService>(),
                        DateTime.UtcNow, _logger, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error while processing the email outbox");
                }
            }
        }
    }
}
