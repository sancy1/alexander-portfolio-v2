// File: BlogService.Infrastructure/BackgroundServices/ScheduledPostPublisherJob.cs
// layer:    Infrastructure / BackgroundServices
// purpose:  Publishes posts whose scheduled_at has passed (status 'scheduled' → 'published').
//           Covers both AI-generated and hands-free scheduled posts — Blog owns the clock.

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
/// Polls for due scheduled posts and transitions them to published via
/// <see cref="PostService.TransitionAsync"/> so outbox events and versioning
/// stay identical to a manual publish.
/// </summary>
public sealed class ScheduledPostPublisherJob : BackgroundService
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(30);
    private const int BatchSize = 20;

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

    private async Task PublishDueAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var posts = scope.ServiceProvider.GetRequiredService<PostService>();

        var now = DateTime.UtcNow;
        var due = await db.Posts
            .Where(p => p.Status == PostStatus.Scheduled
                     && p.ScheduledAt != null
                     && p.ScheduledAt <= now
                     && !p.IsDeleted)
            .OrderBy(p => p.ScheduledAt)
            .Take(BatchSize)
            .Select(p => new { p.Id, p.AuthorId })
            .ToListAsync(ct);

        if (due.Count == 0) return;

        _logger.LogInformation("Publishing {Count} scheduled post(s).", due.Count);

        foreach (var post in due)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                // isAdmin=true: the publisher acts on behalf of the schedule, not the author session.
                var result = await posts.TransitionAsync(
                    post.Id, post.AuthorId, isAdmin: true,
                    PostStatus.Published, scheduledAt: null, ct);
                if (result is null)
                {
                    _logger.LogWarning("Scheduled post {PostId} vanished before publish.", post.Id);
                }
            }
            catch (Exception ex)
            {
                // One bad post must not block the rest; retried next tick.
                _logger.LogError(ex, "Failed to publish scheduled post {PostId}.", post.Id);
            }
        }
    }
}
