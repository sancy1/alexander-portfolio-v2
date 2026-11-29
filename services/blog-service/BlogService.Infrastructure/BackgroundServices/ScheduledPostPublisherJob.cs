// File: BlogService.Infrastructure/BackgroundServices/ScheduledPostPublisherJob.cs
// layer:    Infrastructure / BackgroundServices
// purpose:  Publishes posts whose scheduled_at has passed (S38).
//           Claims due scheduled_publications rows with FOR UPDATE SKIP LOCKED
//           + a lease (next_attempt_at bump), then transitions the post via
//           PostService.TransitionAsync — the status state machine is the
//           exactly-once guard; failures retry with exponential backoff.

using BlogService.Domain.Entities;
using BlogService.Domain.Services;
using BlogService.Infrastructure.Persistence;
using BlogService.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BlogService.Infrastructure.BackgroundServices;

/// <summary>
/// Polls scheduled_publications for due rows, claims them atomically
/// (SKIP LOCKED + 5-minute lease), and publishes via PostService so outbox
/// events and versioning stay identical to a manual publish.
/// </summary>
public sealed class ScheduledPostPublisherJob : BackgroundService
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(30);
    private const int BatchSize = 20;
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ScheduledPostPublisherJob> _logger;

    public ScheduledPostPublisherJob(
        IServiceScopeFactory scopeFactory,
        ILogger<ScheduledPostPublisherJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ScheduledPostPublisherJob starting; tick {Interval}.", TickInterval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublishDueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ScheduledPostPublisherJob tick failed; continuing.");
            }

            try
            {
                await Task.Delay(TickInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation("ScheduledPostPublisherJob stopping.");
    }

    private sealed record Claim(Guid Id, Guid PostId, Guid AuthorId);

    private async Task PublishDueAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var posts = scope.ServiceProvider.GetRequiredService<PostService>();

        var claims = await ClaimDueAsync(db, ct);
        if (claims.Count == 0) return;

        _logger.LogInformation("Publishing {Count} scheduled post(s).", claims.Count);

        foreach (var claim in claims)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                // Exactly-once: only transition posts still in 'scheduled'.
                var post = await db.Posts.AsNoTracking()
                    .Where(p => p.Id == claim.PostId && !p.IsDeleted)
                    .Select(p => new { p.Status, p.AuthorId })
                    .FirstOrDefaultAsync(ct);
                if (post is null || post.Status != PostStatus.Scheduled)
                {
                    await db.Database.ExecuteSqlRawAsync(
                        "UPDATE blog.scheduled_publications SET status = 'cancelled', updated_at = now() WHERE id = {0}",
                        claim.Id);
                    continue;
                }

                // isAdmin=true: the publisher acts on behalf of the schedule.
                await posts.TransitionAsync(
                    claim.PostId, claim.AuthorId, isAdmin: true,
                    PostStatus.Published, scheduledAt: null, ct);
                // TransitionAsync already flipped the queue row to 'published'.
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to publish scheduled post {PostId} (schedule {ScheduleId}).",
                    claim.PostId, claim.Id);
                await RecordFailureAsync(db, ex.Message, claim.Id, ct);
            }
        }
    }

    /// <summary>
    /// Atomically claim up to BatchSize due rows: bumps next_attempt_at as a
    /// lease so other workers skip them, returns the claimed ids.
    /// </summary>
    private async Task<List<Claim>> ClaimDueAsync(AppDbContext db, CancellationToken ct)
    {
        var conn = db.Database.GetDbConnection();
        var closeAfter = conn.State != System.Data.ConnectionState.Open;
        if (closeAfter) await conn.OpenAsync(ct);
        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                UPDATE blog.scheduled_publications
                SET next_attempt_at = now() + @lease, updated_at = now()
                WHERE id IN (
                    SELECT id FROM blog.scheduled_publications
                    WHERE status = 'scheduled'
                      AND scheduled_at <= now()
                      AND (next_attempt_at IS NULL OR next_attempt_at <= now())
                    ORDER BY scheduled_at
                    LIMIT @batch
                    FOR UPDATE SKIP LOCKED
                )
                RETURNING id, post_id, author_id
                """;
            var leaseParam = cmd.CreateParameter();
            leaseParam.ParameterName = "lease";
            leaseParam.Value = LeaseDuration;
            cmd.Parameters.Add(leaseParam);
            var batchParam = cmd.CreateParameter();
            batchParam.ParameterName = "batch";
            batchParam.Value = BatchSize;
            cmd.Parameters.Add(batchParam);

            var claims = new List<Claim>();
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                claims.Add(new Claim(
                    reader.GetGuid(0), reader.GetGuid(1), reader.GetGuid(2)));
            }
            return claims;
        }
        finally
        {
            if (closeAfter) await conn.CloseAsync();
        }
    }

    private async Task RecordFailureAsync(AppDbContext db, string error, Guid scheduleId, CancellationToken ct)
    {
        // attempts++ ; exponential backoff (2^attempts minutes, capped 6h);
        // status → failed once attempts exhausted.
        await db.Database.ExecuteSqlRawAsync(
            """
            UPDATE blog.scheduled_publications
            SET attempts = attempts + 1,
                last_error = {0},
                status = CASE WHEN attempts + 1 >= max_attempts THEN 'failed' ELSE status END,
                next_attempt_at = CASE
                    WHEN attempts + 1 >= max_attempts THEN NULL
                    ELSE now() + (LEAST(power(2, attempts + 1), 360) * interval '1 minute')
                END,
                updated_at = now()
            WHERE id = {1}
            """,
            error.Length > 1000 ? error[..1000] : error,
            scheduleId);
    }
}
