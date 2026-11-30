// File: ActivityService.Infrastructure/BackgroundServices/SourceOutboxPollerJob.cs
// Purpose: Generic outbox poller — one instance per source service.
//          Polls {source}/api/outbox/pending as consumer "activity-service",
//          stages into activity.inbox_messages (dedup), projects, then acks.

using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ActivityService.Application.Interfaces.Events;
using ActivityService.Application.Interfaces.Messaging;
using ActivityService.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ActivityService.Infrastructure.BackgroundServices;

/// <summary>
/// Polls one source service's outbox for pending events, stages them into the
/// activity inbox, projects them into activity_events, and acks per-consumer.
/// Registered once per source service via <see cref="SourceOutboxPollerJobOptions"/>.
/// </summary>
public sealed class SourceOutboxPollerJob : BackgroundService
{
    private const int TickIntervalSeconds = 5;
    private const int BatchSize = 50;
    private const int MaxRetries = 5;
    private const string DeadLetterMessage = "dead-letter: max retries exceeded";
    private const string ConsumerId = "activity-service";

    private readonly SourceOutboxPollerJobOptions _options;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SourceOutboxPollerJob> _logger;

    public SourceOutboxPollerJob(
        SourceOutboxPollerJobOptions options,
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<SourceOutboxPollerJob> logger)
    {
        _options = options;
        _scopeFactory = scopeFactory;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("SourceOutboxPollerJob starting for {Source}; tick {Interval}s.",
            _options.SourceService, TickIntervalSeconds);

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
                _logger.LogError(ex, "SourceOutboxPollerJob tick failed for {Source}; continuing.", _options.SourceService);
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

        _logger.LogInformation("SourceOutboxPollerJob stopping for {Source}.", _options.SourceService);
    }

    private async Task PollAndIngestAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var inbox = scope.ServiceProvider.GetRequiredService<IInboxProcessor>();
        var projector = scope.ServiceProvider.GetRequiredService<IActivityProjector>();

        await DrainBacklogAsync(inbox, projector, ct);
        await FetchAndIngestAsync(inbox, projector, ct);
    }

    private async Task DrainBacklogAsync(IInboxProcessor inbox, IActivityProjector projector, CancellationToken ct)
    {
        var backlog = await inbox.GetUnprocessedAsync(_options.SourceService, BatchSize, ct);
        if (backlog.Count == 0) return;

        _logger.LogDebug("Draining {Count} unprocessed inbox row(s) for {Source}.", backlog.Count, _options.SourceService);

        foreach (var row in backlog)
        {
            ct.ThrowIfCancellationRequested();

            if (row.RetryCount > MaxRetries)
            {
                _logger.LogWarning("Inbox row {EventId} exceeded retry ceiling; dead-lettering.", row.EventId);
                await inbox.MarkAsDeadLetterAsync(_options.SourceService, row.EventId, DeadLetterMessage, ct);
                continue;
            }

            try
            {
                await projector.ProjectAsync(row, ct);
                await inbox.MarkAsProcessedAsync(_options.SourceService, row.EventId, null, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Projection failed for inbox row {EventId}.", row.EventId);
                await inbox.MarkAsProcessedAsync(_options.SourceService, row.EventId, ex.Message, ct);
            }
        }
    }

    private async Task FetchAndIngestAsync(IInboxProcessor inbox, IActivityProjector projector, CancellationToken ct)
    {
        var apiKey = Environment.GetEnvironmentVariable(_options.ApiKeyEnvVar)
            ?? Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY")
            ?? _configuration["InterService:ApiKey"];

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("{EnvVar} / INTER_SERVICE_API_KEY not configured; skipping {Source} outbox fetch.",
                _options.ApiKeyEnvVar, _options.SourceService);
            return;
        }

        var messages = await FetchPendingAsync(apiKey, ct);
        if (messages.Count == 0) return;

        _logger.LogDebug("Fetched {Count} pending event(s) from {Source}.", messages.Count, _options.SourceService);

        var ackIds = new List<Guid>();

        foreach (var msg in messages)
        {
            ct.ThrowIfCancellationRequested();

            // Per-message isolation: a poison payload must not stall the batch.
            try
            {
                var payload = NormalizePayload(msg.Payload);
                if (!IsValidJson(payload))
                {
                    _logger.LogWarning("Skipping event {EventId} from {Source}: payload is not valid JSON.",
                        msg.Id, _options.SourceService);
                    continue; // do not ack — producer may retry with a fixed payload
                }

                var inboxRow = new InboxMessage
                {
                    Id = Guid.NewGuid(),
                    EventId = msg.Id,
                    EventType = msg.EventType,
                    RoutingKey = msg.RoutingKey,
                    SourceService = _options.SourceService,
                    Payload = payload,
                    ReceivedAt = DateTime.UtcNow,
                    Processed = false,
                    ProcessedAt = null,
                    RetryCount = 0,
                    Error = null,
                    CreatedAt = DateTime.UtcNow
                };

                var inserted = await inbox.InsertIfNotExistsAsync(inboxRow, ct);
                ackIds.Add(msg.Id);

                if (!inserted) continue;

                try
                {
                    await projector.ProjectAsync(inboxRow, ct);
                    await inbox.MarkAsProcessedAsync(_options.SourceService, inboxRow.EventId, null, ct);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Projection failed for newly ingested event {EventId}.", inboxRow.EventId);
                    await inbox.MarkAsProcessedAsync(_options.SourceService, inboxRow.EventId, ex.Message, ct);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to stage event {EventId} from {Source}; skipping.", msg.Id, _options.SourceService);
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
            var client = _httpClientFactory.CreateClient(_options.HttpClientName);
            using var req = new HttpRequestMessage(HttpMethod.Post, $"{_options.OutboxPath}/ack");
            req.Headers.Add("X-Api-Key", apiKey);
            // Send both casings: .NET services bind messageIds; ai-studio (Pydantic)
            // binds message_ids. Extra fields are ignored on both sides.
            req.Content = JsonContent.Create(new
            {
                messageIds,
                message_ids = messageIds,
                consumer = ConsumerId
            });

            using var resp = await client.SendAsync(req, ct);
            resp.EnsureSuccessStatusCode();

            _logger.LogDebug("Acknowledged {Count} event(s) to {Source} as consumer {Consumer}.",
                messageIds.Count, _options.SourceService, ConsumerId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to ack {Count} event(s) to {Source}; will retry next tick.",
                messageIds.Count, _options.SourceService);
        }
    }

    private async Task<List<OutboxMessage>> FetchPendingAsync(string apiKey, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient(_options.HttpClientName);
        var url = $"{_options.OutboxPath}/pending?consumer={ConsumerId}&limit={BatchSize}";

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Add("X-Api-Key", apiKey);

        using var resp = await client.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();

        var payload = await resp.Content.ReadFromJsonAsync<OutboxResponse>(cancellationToken: ct);
        return payload?.Messages ?? new List<OutboxMessage>();
    }

    /// <summary>Payload may be a JSON string (envelope text) or a JSON object — normalize to raw text.</summary>
    private static string NormalizePayload(JsonElement? payload)
    {
        if (payload is not { } p) return string.Empty;
        return p.ValueKind == JsonValueKind.String ? (p.GetString() ?? string.Empty) : p.GetRawText();
    }

    /// <summary>True when the payload parses as JSON (object, array, or scalar).</summary>
    private static bool IsValidJson(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload)) return false;
        try
        {
            using var doc = JsonDocument.Parse(payload);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private sealed class OutboxResponse
    {
        [JsonPropertyName("messages")]
        public List<OutboxMessage> Messages { get; set; } = new();

        [JsonPropertyName("count")]
        public int Count { get; set; }
    }

    private sealed class OutboxMessage
    {
        [JsonPropertyName("id")]
        public Guid Id { get; set; }

        [JsonPropertyName("eventType")]
        public string EventType { get; set; } = string.Empty;

        [JsonPropertyName("routingKey")]
        public string RoutingKey { get; set; } = string.Empty;

        /// <summary>Envelope JSON — string on .NET services, may be object on ai-studio.</summary>
        [JsonPropertyName("payload")]
        public JsonElement? Payload { get; set; }

        [JsonPropertyName("createdAt")]
        public DateTime CreatedAt { get; set; }
    }
}

/// <summary>Per-source poller configuration.</summary>
public sealed class SourceOutboxPollerJobOptions
{
    /// <summary>Source service identity, e.g. "auth-service".</summary>
    public required string SourceService { get; init; }

    /// <summary>Named HttpClient to use for this source.</summary>
    public required string HttpClientName { get; init; }

    /// <summary>Env var holding the per-consumer API key for this source.</summary>
    public required string ApiKeyEnvVar { get; init; }

    /// <summary>Outbox route prefix — "/api/outbox" (auth) or "/api/v1/outbox" (others).</summary>
    public required string OutboxPath { get; init; }
}
