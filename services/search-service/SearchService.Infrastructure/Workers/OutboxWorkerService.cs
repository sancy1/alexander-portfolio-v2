using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SearchService.Application.Interfaces.Repositories;
using SearchService.Application.Interfaces.Services;
using SearchService.Domain.Entities;

namespace SearchService.Infrastructure.Workers;

public class OutboxWorkerService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<OutboxWorkerService> _logger;
    private readonly TimeSpan _pollingInterval;
    private readonly int _batchSize;

    public OutboxWorkerService(
        IServiceProvider serviceProvider,
        ILogger<OutboxWorkerService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _pollingInterval = TimeSpan.FromSeconds(
            int.TryParse(Environment.GetEnvironmentVariable("SEARCH_OUTBOX_POLL_SECONDS"), out var s) && s > 0 ? s : 5);
        _batchSize =
            int.TryParse(Environment.GetEnvironmentVariable("SEARCH_OUTBOX_BATCH_SIZE"), out var b) && b > 0 ? b : 10;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("OutboxWorkerService started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessOutboxMessagesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing outbox messages");
            }

            await Task.Delay(_pollingInterval, stoppingToken);
        }

        _logger.LogInformation("OutboxWorkerService stopped");
    }

    private async Task ProcessOutboxMessagesAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var outboxRepository = scope.ServiceProvider.GetRequiredService<ISearchIndexOutboxRepository>();
        var indexingService = scope.ServiceProvider.GetRequiredService<IIndexingService>();

        var pendingMessages = (await outboxRepository.GetPendingAsync(_batchSize, cancellationToken)).ToList();

        // Filter out stale messages (older than 24 hours)
        var maxAge = TimeSpan.FromHours(24);
        var staleThreshold = DateTime.UtcNow - maxAge;
        var freshMessages = pendingMessages.Where(m => m.CreatedAt >= staleThreshold).ToList();
        var staleCount = pendingMessages.Count - freshMessages.Count;

        if (staleCount > 0)
        {
            _logger.LogWarning("Skipping {Count} stale outbox messages older than 24 hours", staleCount);
        }

        foreach (var outbox in freshMessages)
        {
            try
            {
                _logger.LogDebug("Processing outbox message {Id} for {EntityType}/{EntityId}", 
                    outbox.Id, outbox.EntityType, outbox.EntityId);

                // Mark as processing
                outbox.Status = "processing";
                await outboxRepository.UpdateAsync(outbox, cancellationToken);

                // Process based on operation
                switch (outbox.Operation.ToLower())
                {
                    case "create":
                    case "update":
                        await ProcessIndexOperationAsync(outbox, indexingService, cancellationToken);
                        break;
                    case "delete":
                        await ProcessDeleteOperationAsync(outbox, indexingService, cancellationToken);
                        break;
                    default:
                        _logger.LogWarning("Unknown operation {Operation} for outbox message {Id}", 
                            outbox.Operation, outbox.Id);
                        break;
                }

                // Mark as completed
                outbox.Status = "completed";
                outbox.ProcessedAt = DateTime.UtcNow;
                outbox.LastError = null;
                await outboxRepository.UpdateAsync(outbox, cancellationToken);

                _logger.LogDebug("Completed outbox message {Id}", outbox.Id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process outbox message {Id}", outbox.Id);

                outbox.Status = "failed";
                outbox.RetryCount++;
                outbox.LastError = ex.Message;

                if (outbox.RetryCount >= outbox.MaxRetries)
                {
                    outbox.Status = "permanently_failed";
                    _logger.LogError("Outbox message {Id} permanently failed after {RetryCount} retries", 
                        outbox.Id, outbox.RetryCount);
                }

                await outboxRepository.UpdateAsync(outbox, cancellationToken);
            }
        }
    }

    private async Task ProcessIndexOperationAsync(
        SearchIndexOutbox outbox,
        IIndexingService indexingService,
        CancellationToken cancellationToken)
    {
        await indexingService.IndexFromPayloadAsync(outbox.EntityType, outbox.EntityId, outbox.Payload, cancellationToken);
    }

    private async Task ProcessDeleteOperationAsync(
        SearchIndexOutbox outbox,
        IIndexingService indexingService,
        CancellationToken cancellationToken)
    {
        await indexingService.RemoveDocumentAsync(outbox.EntityType, outbox.EntityId, cancellationToken);
    }
}
