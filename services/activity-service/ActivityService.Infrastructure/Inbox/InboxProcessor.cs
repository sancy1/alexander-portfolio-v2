// File: ActivityService.Infrastructure/Inbox/InboxProcessor.cs
// Purpose: Stages, drains, and marks inbound events in activity.inbox_messages.

using ActivityService.Application.Interfaces.Messaging;
using ActivityService.Domain.Entities;
using ActivityService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace ActivityService.Infrastructure.Inbox;

/// <summary>
/// Consumer-side staging. Dedup is atomic via ON CONFLICT (source_service, event_id).
/// MarkAsProcessedAsync must never run before the projector commits.
/// </summary>
public sealed class InboxProcessor : IInboxProcessor
{
    private readonly AppDbContext _dbContext;
    private readonly ILogger<InboxProcessor> _logger;

    public InboxProcessor(AppDbContext dbContext, ILogger<InboxProcessor> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<bool> InsertIfNotExistsAsync(InboxMessage message, CancellationToken ct = default)
    {
        const string sql = @"
INSERT INTO activity.inbox_messages
    (id, event_id, event_type, routing_key, source_service, payload, received_at, processed, retry_count, created_at)
VALUES
    (@id, @event_id, @event_type, @routing_key, @source_service, @payload::jsonb, @received_at, false, 0, @created_at)
ON CONFLICT (source_service, event_id) DO NOTHING
RETURNING id";

        var connection = _dbContext.Database.GetDbConnection();
        var wasClosed = connection.State != System.Data.ConnectionState.Open;
        if (wasClosed)
        {
            await connection.OpenAsync(ct);
        }

        try
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;

            cmd.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Uuid) { Value = message.Id });
            cmd.Parameters.Add(new NpgsqlParameter("event_id", NpgsqlDbType.Uuid) { Value = message.EventId });
            cmd.Parameters.Add(new NpgsqlParameter("event_type", NpgsqlDbType.Varchar) { Value = message.EventType });
            cmd.Parameters.Add(new NpgsqlParameter("routing_key", NpgsqlDbType.Varchar) { Value = (object?)message.RoutingKey ?? DBNull.Value });
            cmd.Parameters.Add(new NpgsqlParameter("source_service", NpgsqlDbType.Varchar) { Value = message.SourceService });
            cmd.Parameters.Add(new NpgsqlParameter("payload", NpgsqlDbType.Text) { Value = message.Payload });
            cmd.Parameters.Add(new NpgsqlParameter("received_at", NpgsqlDbType.TimestampTz) { Value = message.ReceivedAt });
            cmd.Parameters.Add(new NpgsqlParameter("created_at", NpgsqlDbType.TimestampTz) { Value = message.CreatedAt });

            var result = await cmd.ExecuteScalarAsync(ct);

            if (result is Guid)
            {
                _logger.LogDebug("Inbox row inserted for event {EventId} from {Source}", message.EventId, message.SourceService);
                return true;
            }

            _logger.LogDebug("Inbox row already present (duplicate) for event {EventId}", message.EventId);
            return false;
        }
        finally
        {
            if (wasClosed)
            {
                await connection.CloseAsync();
            }
        }
    }

    public async Task<IReadOnlyList<InboxMessage>> GetUnprocessedAsync(string sourceService, int limit, CancellationToken ct = default)
    {
        return await _dbContext.InboxMessages
            .AsNoTracking()
            .Where(m => !m.Processed && m.SourceService == sourceService)
            .OrderBy(m => m.ReceivedAt)
            .Take(limit)
            .ToListAsync(ct);
    }

    public async Task MarkAsProcessedAsync(string sourceService, Guid eventId, string? error = null, CancellationToken ct = default)
    {
        var row = await _dbContext.InboxMessages
            .FirstOrDefaultAsync(m => m.EventId == eventId && m.SourceService == sourceService, ct);

        if (row is null)
        {
            _logger.LogWarning("MarkAsProcessedAsync called for unknown event {EventId}", eventId);
            return;
        }

        if (error is null)
        {
            row.Processed = true;
            row.ProcessedAt = DateTime.UtcNow;
            _logger.LogDebug("Inbox row marked processed for event {EventId}", eventId);
        }
        else
        {
            row.RetryCount = row.RetryCount + 1;
            row.Error = error;
            _logger.LogWarning("Inbox row processing failed for event {EventId}; retry_count={RetryCount}", eventId, row.RetryCount);
        }

        await _dbContext.SaveChangesAsync(ct);
    }

    public async Task MarkAsDeadLetterAsync(string sourceService, Guid eventId, string error, CancellationToken ct = default)
    {
        var row = await _dbContext.InboxMessages
            .FirstOrDefaultAsync(m => m.EventId == eventId && m.SourceService == sourceService, ct);

        if (row is null)
        {
            _logger.LogWarning("MarkAsDeadLetterAsync called for unknown event {EventId} from {Source}", eventId, sourceService);
            return;
        }

        row.Processed = true;
        row.ProcessedAt = DateTime.UtcNow;
        row.RetryCount = row.RetryCount + 1;
        row.Error = $"dead-letter: {error}";
        _logger.LogWarning("Inbox row dead-lettered for event {EventId} from {Source}; retry_count={RetryCount}",
            eventId, sourceService, row.RetryCount);

        await _dbContext.SaveChangesAsync(ct);
    }
}
