// filepath: LandingPageService.Infrastructure/Inbox/InboxProcessor.cs
// layer:    Infrastructure / Inbox
// purpose:  Stages, drains, and marks inbound events in landing_page.inbox_messages

using LandingPageService.Application.Interfaces.Messaging;
using LandingPageService.Domain.Entities;
using LandingPageService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace LandingPageService.Infrastructure.Inbox;

/// <summary>
/// The consumer-side staging implementation. Every method that writes commits its own
/// write; the process step that runs between insert and mark is the handler's own unit
/// of work, not this class's.
/// </summary>
/// <remarks>
/// The rule never to break: MarkAsProcessedAsync must never be called before the
/// handler's transaction has committed. See the interface documentation for the full
/// ordering. The insert uses raw SQL with ON CONFLICT (event_id) DO NOTHING RETURNING id
/// so that deduplication is atomic and does not poison the EF change tracker.
/// </remarks>
public sealed class InboxProcessor : IInboxProcessor
{
    private readonly AppDbContext _dbContext;
    private readonly ILogger<InboxProcessor> _logger;

    /// <summary>Creates the processor.</summary>
    /// <param name="dbContext">The scoped database context.</param>
    /// <param name="logger">The logger.</param>
    public InboxProcessor(AppDbContext dbContext, ILogger<InboxProcessor> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<bool> InsertIfNotExistsAsync(InboxMessage message, CancellationToken ct = default)
    {
        const string sql = @"
INSERT INTO landing_page.inbox_messages
    (id, event_id, event_type, routing_key, source_service, payload, received_at, processed, retry_count, created_at)
VALUES
    (@id, @event_id, @event_type, @routing_key, @source_service, @payload::jsonb, @received_at, false, 0, @created_at)
ON CONFLICT (event_id) DO NOTHING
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
                _logger.LogDebug("Inbox row inserted for event {EventId}", message.EventId);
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

    /// <inheritdoc />
    public async Task<IReadOnlyList<InboxMessage>> GetUnprocessedAsync(int limit, CancellationToken ct = default)
    {
        var rows = await _dbContext.InboxMessages
            .AsNoTracking()
            .Where(m => !m.Processed)
            .OrderBy(m => m.ReceivedAt)
            .Take(limit)
            .ToListAsync(ct);

        return rows;
    }

    /// <inheritdoc />
    public async Task MarkAsProcessedAsync(Guid eventId, string? error = null, CancellationToken ct = default)
    {
        var row = await _dbContext.InboxMessages
            .FirstOrDefaultAsync(m => m.EventId == eventId, ct);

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
}
