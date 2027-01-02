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

    /// <summary>When the loop last came round; read by the health check.</summary>
    public static DateTime LastCycleUtc { get; private set; } = DateTime.UtcNow;

    /// <summary>After a key change (with the previous key still configured), re-encrypts stored tokens.</summary>
    private async Task RotateTokensAsync(CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        if (string.IsNullOrWhiteSpace(config["WhatsApp:PreviousTokenEncryptionKey"])) return;
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var rotated = 0;
        foreach (var c in await db.WhatsAppConnections.Where(c => c.EncryptedAccessToken != null).ToListAsync(ct))
            if (TokenKeys.Rotate(c.EncryptedAccessToken!, config, c.SalonId) is { } updated) { c.EncryptedAccessToken = updated; rotated++; }
        await db.SaveChangesAsync(ct);
        _logger.LogInformation("WhatsApp token key rotation: {Count} token(s) re-encrypted.", rotated);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using (var scope = _scopes.CreateScope())
            foreach (var problem in WhatsAppConfig.Problems(scope.ServiceProvider.GetRequiredService<IConfiguration>()))
                _logger.LogError("WhatsApp configuration: {Problem}", problem);

        try { await RotateTokensAsync(stoppingToken); }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            _logger.LogError("WhatsApp token key rotation failed: {Error}", ex.GetType().Name);
        }

        var nextPurge = DateTime.UtcNow.AddMinutes(1);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (DateTime.UtcNow >= nextPurge)
                {
                    using var scope = _scopes.CreateScope();
                    var days = Retention.Days(scope.ServiceProvider.GetRequiredService<IConfiguration>());
                    var removed = await Retention.PurgeAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
                        DateTime.UtcNow.AddDays(-days), stoppingToken);
                    nextPurge = DateTime.UtcNow.Add(removed > 0 ? TimeSpan.FromMinutes(1) : TimeSpan.FromHours(6));
                }
                LastCycleUtc = DateTime.UtcNow;
                List<Guid> ids, orphaned;
                using (var scope = _scopes.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    // Nothing is in flight at this point (one instance, cycles do not overlap).
                    orphaned = await db.WhatsAppMessages.Where(m => m.Author == MessageAuthor.Customer && m.Status == DeliveryStatus.Pending)
                        .Select(m => m.ConversationId).Distinct().Take(20).ToListAsync(stoppingToken);
                    ids = await db.WhatsAppMessages.Where(m => m.Author == MessageAuthor.Customer && m.ProcessedAt == null)
                        .Select(m => m.ConversationId).Distinct().Take(8).ToListAsync(stoppingToken);
                }
                foreach (var id in orphaned)
                {
                    using var scope = _scopes.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<ConversationProcessor>().RecoverAsync(id, stoppingToken);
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
                        _logger.LogError("Processing conversation {ConversationId} failed: {Error}", id, ex.GetType().Name);
                    }
                }));
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError("WhatsApp worker cycle failed: {Error}", ex.GetType().Name);
            }
            try { await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken); }
            catch (OperationCanceledException) { }
        }
    }
}
