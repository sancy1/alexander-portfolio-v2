// File: ActivityService.Infrastructure/BackgroundServices/ActivityRetentionJob.cs
// Purpose: Daily retention — bounds storage and enforces PII minimization.
//          · inbox_messages: delete processed rows older than 7 days
//          · activity_events.payload: null out after 90 days (PII scrub)
//          · activity_events: delete rows older than 180 days (hot retention)

using ActivityService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ActivityService.Infrastructure.BackgroundServices;

/// <summary>
/// Runs once per day (first run 10 minutes after startup). All deletes are
/// batched and idempotent; failures are logged and retried next day.
/// </summary>
public sealed class ActivityRetentionJob : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);
    private static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(10);

    private const int InboxRetentionDays = 7;
    private const int PayloadRetentionDays = 90;
    private const int EventRetentionDays = 180;
    private const int BatchSize = 5000;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ActivityRetentionJob> _logger;

    public ActivityRetentionJob(IServiceScopeFactory scopeFactory, ILogger<ActivityRetentionJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(InitialDelay, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunRetentionAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ActivityRetentionJob tick failed; will retry in 24h.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task RunRetentionAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var inboxCutoff = DateTime.UtcNow.AddDays(-InboxRetentionDays);
        var payloadCutoff = DateTime.UtcNow.AddDays(-PayloadRetentionDays);
        var eventCutoff = DateTime.UtcNow.AddDays(-EventRetentionDays);

        // 1. Delete processed inbox rows older than 7 days (batched).
        var inboxDeleted = 0;
        int batch;
        do
        {
            batch = await db.Database.ExecuteSqlInterpolatedAsync($@"
                DELETE FROM activity.inbox_messages
                WHERE id IN (
                    SELECT id FROM activity.inbox_messages
                    WHERE processed = true AND received_at < {inboxCutoff}
                    LIMIT {BatchSize}
                )", ct);
            inboxDeleted += batch;
        } while (batch == BatchSize && !ct.IsCancellationRequested);

        // 2. Null out payloads older than 90 days (PII scrub; row kept for timeline).
        var payloadScrubbed = await db.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE activity.activity_events
            SET payload = NULL
            WHERE payload IS NOT NULL AND created_at < {payloadCutoff}", ct);

        // 3. Delete activity events older than 180 days (hot retention).
        var eventsDeleted = 0;
        do
        {
            batch = await db.Database.ExecuteSqlInterpolatedAsync($@"
                DELETE FROM activity.activity_events
                WHERE id IN (
                    SELECT id FROM activity.activity_events
                    WHERE created_at < {eventCutoff}
                    LIMIT {BatchSize}
                )", ct);
            eventsDeleted += batch;
        } while (batch == BatchSize && !ct.IsCancellationRequested);

        _logger.LogInformation(
            "Retention complete: inbox_deleted={InboxDeleted}, payloads_scrubbed={PayloadsScrubbed}, events_deleted={EventsDeleted}",
            inboxDeleted, payloadScrubbed, eventsDeleted);
    }
}
