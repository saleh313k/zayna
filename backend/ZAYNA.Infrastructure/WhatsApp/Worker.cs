using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ZAYNA.Core.WhatsApp;
using ZAYNA.Infrastructure.Data;

namespace ZAYNA.Infrastructure.WhatsApp;

/// <summary>Processes stored inbound messages. The database is the queue, so restarts lose nothing unclaimed.
/// Like the reminder scheduler, this assumes ONE API instance.</summary>
public class WhatsAppWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<WhatsAppWorker> _logger;
    public WhatsAppWorker(IServiceScopeFactory scopes, ILogger<WhatsAppWorker> logger) { _scopes = scopes; _logger = logger; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                List<Guid> ids;
                using (var scope = _scopes.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    ids = await db.WhatsAppMessages.Where(m => m.Author == MessageAuthor.Customer && m.ProcessedAt == null)
                        .Select(m => m.ConversationId).Distinct().Take(8).ToListAsync(stoppingToken);
                }
                await Task.WhenAll(ids.Select(async id =>
                {
                    try
                    {
                        using var scope = _scopes.CreateScope();
                        await scope.ServiceProvider.GetRequiredService<ConversationProcessor>().ProcessAsync(id, stoppingToken);
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        _logger.LogError(ex, "Processing conversation {ConversationId} failed", id);
                    }
                }));
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "WhatsApp worker cycle failed");
            }
            try { await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken); }
            catch (OperationCanceledException) { }
        }
    }
}
