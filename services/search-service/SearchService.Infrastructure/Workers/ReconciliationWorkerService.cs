using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Application.Interfaces.Services;

namespace SearchService.Infrastructure.Workers;

public class ReconciliationWorkerService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ReconciliationWorkerService> _logger;
    private readonly TimeSpan _reconciliationInterval;

    public ReconciliationWorkerService(
        IServiceProvider serviceProvider,
        ILogger<ReconciliationWorkerService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _reconciliationInterval = TimeSpan.FromMinutes(
            double.TryParse(Environment.GetEnvironmentVariable("SEARCH_RECONCILIATION_INTERVAL_MINUTES"), out var m) && m > 0 ? m : 60);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ReconciliationWorkerService started");

        // Wait for initial delay to let other services start
        await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PerformReconciliationAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during reconciliation");
            }

            await Task.Delay(_reconciliationInterval, stoppingToken);
        }

        _logger.LogInformation("ReconciliationWorkerService stopped");
    }

    private async Task PerformReconciliationAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting reconciliation process");

        using var scope = _serviceProvider.CreateScope();
        var documentRepository = scope.ServiceProvider.GetRequiredService<ISearchDocumentRepository>();
        var outboxRepository = scope.ServiceProvider.GetRequiredService<ISearchIndexOutboxRepository>();
        var indexingService = scope.ServiceProvider.GetRequiredService<IIndexingService>();

        // Get indexing health
        var health = await indexingService.GetIndexingHealthAsync(cancellationToken);
        
        _logger.LogInformation("Indexing health: {TotalDocuments} documents, {PendingOutbox} pending, {FailedOutbox} failed", 
            health.TotalDocuments, health.PendingOutboxMessages, health.FailedOutboxMessages);

        // Check for stale documents (older than 24 hours)
        var staleThreshold = DateTime.UtcNow.AddHours(-24);
        var allDocuments = await documentRepository.GetAllAsync(cancellationToken);
        var staleDocuments = allDocuments.Where(d => d.IndexedAt < staleThreshold).ToList();

        if (staleDocuments.Any())
        {
            _logger.LogWarning("Found {Count} stale documents older than 24 hours", staleDocuments.Count);
            
            // Trigger reindexing for stale documents
            foreach (var doc in staleDocuments.Take(10)) // Limit to 10 per reconciliation
            {
                try
                {
                    await indexingService.ReindexDocumentAsync(doc.EntityType, doc.EntityId, cancellationToken);
                    _logger.LogDebug("Reindexed stale document {EntityType}/{EntityId}", doc.EntityType, doc.EntityId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to reindex stale document {EntityType}/{EntityId}", doc.EntityType, doc.EntityId);
                }
            }
        }

        // Check for failed outbox messages that need retry
        var failedCount = await outboxRepository.GetFailedCountAsync(cancellationToken);
        if (failedCount > 0)
        {
            _logger.LogWarning("Found {Count} failed outbox messages", failedCount);
            
            // Reset failed messages that haven't exceeded max retries and aren't too old
            var pendingMessages = await outboxRepository.GetPendingAsync(100, cancellationToken);
            var maxAge = TimeSpan.FromHours(24); // Don't retry messages older than 24 hours
            var retryableMessages = pendingMessages.Where(m => 
                m.Status == "failed" && 
                m.RetryCount < m.MaxRetries &&
                (DateTime.UtcNow - m.CreatedAt) < maxAge).ToList();

            foreach (var message in retryableMessages)
            {
                try
                {
                    message.Status = "pending";
                    // Don't reset RetryCount - let it increment naturally on next failure
                    message.LastError = null;
                    await outboxRepository.UpdateAsync(message, cancellationToken);
                    _logger.LogDebug("Reset failed outbox message {Id} for retry (attempt {RetryCount}/{MaxRetries})", 
                        message.Id, message.RetryCount + 1, message.MaxRetries);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to reset outbox message {Id}", message.Id);
                }
            }

            // Log messages that are too old or exceeded max retries
            var nonRetryable = pendingMessages.Where(m => 
                m.Status == "failed" && 
                (m.RetryCount >= m.MaxRetries || (DateTime.UtcNow - m.CreatedAt) >= maxAge)).ToList();
            
            if (nonRetryable.Any())
            {
                _logger.LogWarning("Found {Count} non-retryable failed messages (max retries exceeded or too old)", nonRetryable.Count);
            }
        }

        // Update last reconciliation timestamp
        _logger.LogInformation("Reconciliation completed successfully");
    }
}
