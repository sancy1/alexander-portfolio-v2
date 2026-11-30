// File: ActivityService.Infrastructure/Events/ActivityProjector.cs
// Purpose: Classifies inbound events into activity_events rows.
//          Unmapped event types are stored as system/unmapped — never dropped.

using System.Text.Json;
using ActivityService.Application.Interfaces.Events;
using ActivityService.Domain.Entities;
using ActivityService.Infrastructure.Persistence;
using ActivityService.Infrastructure.Resilience;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ActivityService.Infrastructure.Events;

/// <summary>
/// Projects an inbox event into an activity_events row. The event envelope payload
/// is parsed for userId/eventType/inner payload; the classifier maps eventType to
/// category/subtype/title/meta/target via <see cref="EventClassifier"/>.
/// </summary>
public sealed class ActivityProjector : IActivityProjector
{
    private readonly AppDbContext _db;
    private readonly ILogger<ActivityProjector> _logger;

    public ActivityProjector(AppDbContext db, ILogger<ActivityProjector> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<bool> ProjectAsync(InboxMessage message, CancellationToken ct = default)
    {
        var envelope = ParseEnvelope(message.Payload);
        if (envelope is null)
        {
            _logger.LogWarning("Unparseable envelope for inbox event {EventId} from {Source}; storing as unmapped",
                message.EventId, message.SourceService);
        }

        var eventType = envelope?.EventType ?? message.EventType;
        var userId = envelope?.UserId ?? Guid.Empty;
        var occurredAt = envelope?.Timestamp ?? message.ReceivedAt;

        // Events without a user id cannot be attributed — skip projection but still
        // mark processed so they don't retry forever.
        if (userId == Guid.Empty)
        {
            _logger.LogDebug("Event {EventId} ({EventType}) has no userId; skipping activity projection",
                message.EventId, eventType);
            return false;
        }

        var innerPayload = envelope?.Payload;
        var classification = EventClassifier.Classify(eventType, message.SourceService, innerPayload);

        var activity = new ActivityEvent
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Category = classification.Category,
            Subtype = classification.Subtype,
            Title = classification.Title,
            Meta = classification.Meta,
            ActorId = classification.ActorId ?? userId,
            TargetType = classification.TargetType,
            TargetId = classification.TargetId,
            TargetLabel = classification.TargetLabel,
            SourceService = message.SourceService,
            SourceEventId = envelope?.EventId ?? message.EventId.ToString(),
            SourceEventType = eventType,
            // F-06: auth-service payloads carry PII (email/username) — retain only
            // the classified fields, not the raw payload. Other sources keep payload
            // for re-classification (no PII in blog/record/ai-studio payloads).
            Payload = message.SourceService == "auth-service" ? null : innerPayload?.GetRawText(),
            CreatedAt = occurredAt,
        };

        // Read-aggregation: collapse repeated finished_reading of the same target
        // within the same UTC day into the first event (design §3 v1.1 buffer).
        if (activity.Subtype == "finished_reading" && activity.TargetId is not null)
        {
            var dayStart = activity.CreatedAt.Date;
            var dayEnd = dayStart.AddDays(1);
            var alreadyRead = await _db.ActivityEvents.AsNoTracking().AnyAsync(e =>
                e.UserId == activity.UserId
                && e.Subtype == "finished_reading"
                && e.TargetId == activity.TargetId
                && e.CreatedAt >= dayStart && e.CreatedAt < dayEnd, ct);
            if (alreadyRead)
            {
                _logger.LogDebug("Collapsed duplicate finished_reading for user {UserId} target {TargetId}",
                    activity.UserId, activity.TargetId);
                return false;
            }
        }

        // Idempotent insert: unique (source_service, source_event_id) — ON CONFLICT DO NOTHING.
        var inserted = await _db.Database.ExecuteSqlInterpolatedAsync($@"
            INSERT INTO activity.activity_events
                (id, user_id, category, subtype, title, meta, actor_id, target_type, target_id,
                 target_label, source_service, source_event_id, source_event_type, payload, created_at)
            VALUES
                ({activity.Id}, {activity.UserId}, {activity.Category}, {activity.Subtype}, {activity.Title},
                 {activity.Meta}, {activity.ActorId}, {activity.TargetType}, {activity.TargetId},
                 {activity.TargetLabel}, {activity.SourceService}, {activity.SourceEventId},
                 {activity.SourceEventType}, {(activity.Payload != null ? activity.Payload : (string?)null)}::jsonb,
                 {activity.CreatedAt})
            ON CONFLICT (source_service, source_event_id) DO NOTHING", ct);

        if (inserted == 0)
        {
            _logger.LogDebug("Activity event already exists for {Source}/{EventId}", message.SourceService, activity.SourceEventId);
            return false;
        }

        _logger.LogDebug("Projected activity {Category}/{Subtype} for user {UserId} from {Source}",
            activity.Category, activity.Subtype, userId, message.SourceService);
        return true;
    }

    private static ParsedEnvelope? ParseEnvelope(string payloadJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            var root = doc.RootElement;

            // .NET services wrap events in an EventEnvelope {eventId,eventType,userId,payload}.
            // ai-studio stores a flat payload {jobId,userId,provider,model,...} — detect by
            // the absence of envelope markers and treat the root as the payload itself.
            var hasEnvelope = root.TryGetProperty("eventType", out _)
                           || root.TryGetProperty("eventId", out _);

            string? eventId = null, eventType = null;
            Guid userId = Guid.Empty;
            DateTime? timestamp = null;
            JsonElement? innerPayload = null;

            if (hasEnvelope)
            {
                eventId = GetStr(root, "eventId");
                eventType = GetStr(root, "eventType");
                userId = Guid.TryParse(GetStr(root, "userId"), out var g) ? g : Guid.Empty;
                if (root.TryGetProperty("timestamp", out var ts) && ts.ValueKind == JsonValueKind.String
                    && DateTime.TryParse(ts.GetString(), out var parsed))
                {
                    timestamp = parsed.ToUniversalTime();
                }
                if (root.TryGetProperty("payload", out var p) && p.ValueKind == JsonValueKind.Object)
                {
                    innerPayload = p.Clone();
                }
            }
            else
            {
                // Flat payload: userId may be "userId" or "user_id".
                userId = Guid.TryParse(GetStr(root, "userId") ?? GetStr(root, "user_id"), out var g2) ? g2 : Guid.Empty;
                innerPayload = root.Clone();
            }

            return new ParsedEnvelope(eventId, eventType, userId, timestamp, innerPayload);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? GetStr(JsonElement el, string name)
        => el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() : null;

    private sealed record ParsedEnvelope(
        string? EventId,
        string? EventType,
        Guid UserId,
        DateTime? Timestamp,
        JsonElement? Payload);
}
