// filepath: LandingPageService.Infrastructure/BackgroundServices/AuthInboxPollerJob.cs
// layer:    Infrastructure / BackgroundServices
// purpose:  Polls notification-service outbox every 10 seconds, ingests into landing inbox, dispatches

using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using LandingPageService.Application.Interfaces.Events;
using LandingPageService.Application.Interfaces.Messaging;
using LandingPageService.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LandingPageService.Infrastructure.BackgroundServices;

/// <summary>
/// Background service that polls notification-service for outbox events, ingests them into the
/// landing inbox with dedup, dispatches them, and acknowledges receipt back to notification.
/// </summary>
/// <remarks>
/// The job is singleton (a BackgroundService); the scoped IInboxProcessor and
/// IEventHandlerRegistry are resolved per-tick through IServiceScopeFactory to avoid a
/// captive dependency on AppDbContext. ACK is acknowledgement of receipt, not of
/// processing: an event is acked as soon as it is recorded in the inbox, whether the
/// row was inserted or was already present. If dispatch fails, the row stays unprocessed
/// and is retried from the backlog on the next tick, not by re-fetching from notification.
/// The loop never crashes: any exception is logged and the next tick proceeds.
/// </remarks>
public sealed class AuthInboxPollerJob : BackgroundService
{
    private const int TickIntervalSeconds = 10;
    private const int BatchSize = 20;
    private const int MaxRetries = 5;
    private const string DeadLetterMessage = "dead-letter: max retries exceeded";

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
        var baseUrl = _configuration["NOTIFICATION_SERVICE_URL"];
        // Prefer the per-service key (bound to "landing-page-service" identity on
        // notification-service); fall back to the legacy shared key during migration.
        var apiKey = Environment.GetEnvironmentVariable("LANDING_SERVICE_API_KEY")
            ?? Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY")
            ?? _configuration["InterService:ApiKey"];

        _logger.LogInformation(
            "Poller config: NOTIFICATION_SERVICE_URL present = {HasUrl}, InterService:ApiKey present = {HasKey}",
            !string.IsNullOrWhiteSpace(baseUrl),
            !string.IsNullOrWhiteSpace(apiKey));

        if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("NOTIFICATION_SERVICE_URL or InterService:ApiKey not configured; skipping fetch.");
            return;
        }

        var messages = await FetchPendingAsync(baseUrl, apiKey, ct);
        if (messages.Count == 0)
        {
            return;
        }

        _logger.LogDebug("Fetched {Count} pending event(s) from notification-service.", messages.Count);

        var ackList = new List<Guid>();

        foreach (var msg in messages)
        {
            ct.ThrowIfCancellationRequested();

            var inboxRow = new InboxMessage
            {
                Id = Guid.NewGuid(),
                EventId = msg.Id,
                EventType = msg.EventType,
                RoutingKey = msg.RoutingKey,
                SourceService = "notification-service",
                Payload = msg.Payload,
                ReceivedAt = DateTime.UtcNow,
                Processed = false,
                ProcessedAt = null,
                RetryCount = 0,
                Error = null,
                CreatedAt = DateTime.UtcNow
            };

            var inserted = await inbox.InsertIfNotExistsAsync(inboxRow, ct);

            // ACK receipt regardless of whether the row was inserted or was a duplicate.
            ackList.Add(msg.Id);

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

        if (ackList.Count > 0)
        {
            await AckAsync(baseUrl, apiKey, ackList, ct);
            _logger.LogInformation("Acknowledged {Count} event(s) to notification-service.", ackList.Count);
        }
    }

    private async Task<List<AuthOutboxMessage>> FetchPendingAsync(string baseUrl, string apiKey, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient("notification-service");
        var url = "/api/v1/outbox/pending?consumer=landing-page-service&limit=" + BatchSize;

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Add("X-Api-Key", apiKey);

        using var resp = await client.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();

        var payload = await resp.Content.ReadFromJsonAsync<AuthOutboxResponse>(cancellationToken: ct);
        return payload?.Messages ?? new List<AuthOutboxMessage>();
    }

    private async Task AckAsync(string baseUrl, string apiKey, List<Guid> eventIds, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient("notification-service");
        var url = "/api/v1/outbox/ack";

        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Add("X-Api-Key", apiKey);
        req.Content = JsonContent.Create(new AuthAckRequest { Consumer = "landing-page-service", MessageIds = eventIds });

        using var resp = await client.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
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

    private sealed class AuthAckRequest
    {
        [JsonPropertyName("consumer")]
        public string Consumer { get; set; } = string.Empty;

        [JsonPropertyName("messageIds")]
        public List<Guid> MessageIds { get; set; } = new();
    }
}
