// filepath: RecordService.Infrastructure/BackgroundServices/AuthInboxPollerJob.cs
// layer:    Infrastructure / BackgroundServices
// purpose:  Polls auth-service outbox every 5 seconds as consumer "record-service",
//           ingests into blog inbox, dispatches, then acks per-consumer (S00).
//           Per-consumer ack never touches the global ProcessedAt flag, so
//           notification-service's legacy ack flow is completely unaffected.

using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using RecordService.Application.Interfaces.Events;
using RecordService.Application.Interfaces.Messaging;
using RecordService.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace RecordService.Infrastructure.BackgroundServices;

/// <summary>
/// Background service that polls auth-service for outbox events, ingests them into the
/// blog inbox with dedup, and dispatches them to registered handlers.
/// </summary>
/// <remarks>
/// The job is singleton (a BackgroundService); the scoped IInboxProcessor and
/// IEventHandlerRegistry are resolved per-tick through IServiceScopeFactory to avoid a
/// captive dependency on AppDbContext. The loop never crashes: any exception is logged
/// and the next tick proceeds. HTTP calls go through the named "auth-service"
/// HttpClient, which carries the Portfolio.Resilience handler (retry + circuit breaker).
/// </remarks>
public sealed class AuthInboxPollerJob : BackgroundService
{
    private const int TickIntervalSeconds = 5;
    private const int BatchSize = 20;
    private const int MaxRetries = 5;
    private const string DeadLetterMessage = "dead-letter: max retries exceeded";
    private const string SourceService = "auth-service";
    private const string ConsumerId = "record-service";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthInboxPollerJob> _logger;

    /// <summary>Creates the job.</summary>
    public AuthInboxPollerJob(
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<AuthInboxPollerJob> logger)
    {
        _scopeFactory = scopeFactory;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("AuthInboxPollerJob starting; tick interval {Interval}s.", TickIntervalSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PollAndIngestAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AuthInboxPollerJob tick failed; continuing.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(TickIntervalSeconds), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation("AuthInboxPollerJob stopping.");
    }

    private async Task PollAndIngestAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var inbox = scope.ServiceProvider.GetRequiredService<IInboxProcessor>();
        var registry = scope.ServiceProvider.GetRequiredService<IEventHandlerRegistry>();

        await DrainBacklogAsync(inbox, registry, ct);
        await FetchAndIngestAsync(inbox, registry, ct);
    }

    private async Task DrainBacklogAsync(IInboxProcessor inbox, IEventHandlerRegistry registry, CancellationToken ct)
    {
        var backlog = await inbox.GetUnprocessedAsync(BatchSize, ct);
        if (backlog.Count == 0)
        {
            return;
        }

        _logger.LogDebug("Draining {Count} unprocessed inbox row(s).", backlog.Count);

        foreach (var row in backlog)
        {
            ct.ThrowIfCancellationRequested();

            if (row.RetryCount > MaxRetries)
            {
                _logger.LogWarning(
                    "Inbox row {EventId} exceeded retry ceiling ({RetryCount}); dead-lettering.",
                    row.EventId, row.RetryCount);
                await inbox.MarkAsProcessedAsync(row.EventId, DeadLetterMessage, ct);
                continue;
            }

            try
            {
                await registry.DispatchAsync(row, ct);
                await inbox.MarkAsProcessedAsync(row.EventId, null, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Dispatch failed for inbox row {EventId}.", row.EventId);
                await inbox.MarkAsProcessedAsync(row.EventId, ex.Message, ct);
            }
        }
    }

    private async Task FetchAndIngestAsync(IInboxProcessor inbox, IEventHandlerRegistry registry, CancellationToken ct)
    {
        // Prefer the per-service key (bound to "record-service" identity on auth-service);
        // fall back to the legacy shared key during migration.
        var apiKey = Environment.GetEnvironmentVariable("record_service_API_KEY")
            ?? Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY")
            ?? _configuration["InterService:ApiKey"];

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("record_service_API_KEY / INTER_SERVICE_API_KEY not configured; skipping auth outbox fetch.");
            return;
        }

        var messages = await FetchPendingAsync(apiKey, ct);
        if (messages.Count == 0)
        {
            return;
        }

        _logger.LogDebug("Fetched {Count} pending event(s) from auth-service.", messages.Count);

        // Ack semantics (S00): an auth outbox row is acked once the event is durably
        // staged in record.inbox_messages — inserted OR already present (dedup). Handler
        // failures are retried from the inbox backlog independently, so acking here
        // never loses an event. Per-consumer ack: notification's global ack is
        // unaffected and vice versa.
        var ackIds = new List<Guid>();

        foreach (var msg in messages)
        {
            ct.ThrowIfCancellationRequested();

            var inboxRow = new InboxMessage
            {
                Id = Guid.NewGuid(),
                EventId = msg.Id,
                EventType = msg.EventType,
                RoutingKey = msg.RoutingKey,
                SourceService = SourceService,
                Payload = msg.Payload,
                ReceivedAt = DateTime.UtcNow,
                Processed = false,
                ProcessedAt = null,
                RetryCount = 0,
                Error = null,
                CreatedAt = DateTime.UtcNow
            };

            var inserted = await inbox.InsertIfNotExistsAsync(inboxRow, ct);

            // Durably staged (new or duplicate) -> safe to ack for this consumer.
            ackIds.Add(msg.Id);

            if (!inserted)
            {
                continue;
            }

            try
            {
                await registry.DispatchAsync(inboxRow, ct);
                await inbox.MarkAsProcessedAsync(inboxRow.EventId, null, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Dispatch failed for newly ingested event {EventId}.", inboxRow.EventId);
                await inbox.MarkAsProcessedAsync(inboxRow.EventId, ex.Message, ct);
            }
        }

        if (ackIds.Count > 0)
        {
            await AckAsync(apiKey, ackIds, ct);
        }
    }

    private async Task AckAsync(string apiKey, List<Guid> messageIds, CancellationToken ct)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("auth-service");
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/outbox/ack");
            req.Headers.Add("X-Api-Key", apiKey);
            req.Content = JsonContent.Create(new { messageIds, consumer = ConsumerId });

            using var resp = await client.SendAsync(req, ct);
            resp.EnsureSuccessStatusCode();

            _logger.LogDebug("Acknowledged {Count} event(s) to auth-service as consumer {Consumer}.",
                messageIds.Count, ConsumerId);
        }
        catch (Exception ex)
        {
            // Ack failure is non-fatal: unacked rows are simply re-fetched next tick
            // and deduped by inbox event_id. Logged for visibility.
            _logger.LogWarning(ex, "Failed to ack {Count} event(s) to auth-service; will retry next tick.",
                messageIds.Count);
        }
    }

    private async Task<List<AuthOutboxMessage>> FetchPendingAsync(string apiKey, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient("auth-service");
        var url = "/api/outbox/pending?consumer=" + ConsumerId + "&limit=" + BatchSize;

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Add("X-Api-Key", apiKey);

        using var resp = await client.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();

        var payload = await resp.Content.ReadFromJsonAsync<AuthOutboxResponse>(cancellationToken: ct);
        return payload?.Messages ?? new List<AuthOutboxMessage>();
    }

    private sealed class AuthOutboxResponse
    {
        [JsonPropertyName("messages")]
        public List<AuthOutboxMessage> Messages { get; set; } = new();

        [JsonPropertyName("count")]
        public int Count { get; set; }
    }

    private sealed class AuthOutboxMessage
    {
        [JsonPropertyName("id")]
        public Guid Id { get; set; }

        [JsonPropertyName("eventType")]
        public string EventType { get; set; } = string.Empty;

        [JsonPropertyName("routingKey")]
        public string RoutingKey { get; set; } = string.Empty;

        [JsonPropertyName("payload")]
        public string Payload { get; set; } = string.Empty;

        [JsonPropertyName("createdAt")]
        public DateTime CreatedAt { get; set; }
    }
}
