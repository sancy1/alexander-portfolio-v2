namespace ProfessionalNetworkService.Application.DTOs.Recommendations;

public class RecommendationListResponseDto
{
    public IEnumerable<RecommendationDto> Items { get; set; } = new List<RecommendationDto>();
    public RecommendationCountsDto Counts { get; set; } = new();
    public IEnumerable<RecommendationDto> Featured { get; set; } = new List<RecommendationDto>();
    public PaginationDto Pagination { get; set; } = new();
}

public class RecommendationCountsDto
{
    public int All { get; set; }
    public int Work { get; set; }
    public int Projects { get; set; }
    public int Mentors { get; set; }
}

public class PaginationDto
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
    public bool HasNextPage { get; set; }
    public bool HasPreviousPage { get; set; }
}

public class RecommendationSubmissionDto
{
    public string Quote { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty; // Work, Projects, Mentors
    public string? OptionalUrl { get; set; }
}

public class UserRecommendationDto : RecommendationDto
{
    public string Status { get; set; } = string.Empty;
    public string? SubmittedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; }
}
