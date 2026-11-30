// File: ActivityService.Application/Interfaces/Services/IActivityQueryService.cs
// Purpose: Read-side contract for the member activity timeline.

namespace ActivityService.Application.Interfaces.Services;

/// <summary>One item in the activity feed.</summary>
public sealed record ActivityItemDto(
    Guid Id,
    string Category,
    string Subtype,
    string IconHint,
    string Title,
    string? Meta,
    string? TargetType,
    string? TargetId,
    string? TargetLabel,
    string? DeepLink,
    DateTime CreatedAt,
    string DayGroup);

/// <summary>Cursor-paginated feed response.</summary>
public sealed record ActivityFeedResult(
    IReadOnlyList<ActivityItemDto> Items,
    string? NextCursor,
    bool HasMore);

/// <summary>Period-scoped stat counters for the 4 stat cards.</summary>
public sealed record ActivityStatsDto(
    int Actions,
    int ArticlesRead,
    int PostsPublished,
    int CommunityReplies);

/// <summary>One day bucket for the trend chart.</summary>
public sealed record ActivityTrendPointDto(string Date, int Count);

/// <summary>One category slice for the breakdown widget.</summary>
public sealed record ActivityBreakdownItemDto(string Category, int Count, double Pct);

/// <summary>A day-bucketed group of feed items (Today/Yesterday/This week/date).</summary>
public sealed record ActivityDayGroupDto(string Label, List<ActivityItemDto> Items);

/// <summary>Read-side queries for the member activity timeline.</summary>
public interface IActivityQueryService
{
    Task<ActivityFeedResult> GetFeedAsync(
        Guid userId, string? type, string? q, string? cursor, int limit, CancellationToken ct = default);

    Task<IReadOnlyList<ActivityDayGroupDto>> GetDayGroupsAsync(
        Guid userId, string? type, string? q, string? cursor, int limit, CancellationToken ct = default);

    Task<ActivityStatsDto> GetStatsAsync(Guid userId, string period, CancellationToken ct = default);

    Task<IReadOnlyList<ActivityTrendPointDto>> GetTrendAsync(Guid userId, int days, CancellationToken ct = default);

    Task<IReadOnlyList<ActivityBreakdownItemDto>> GetBreakdownAsync(Guid userId, string period, CancellationToken ct = default);
}
