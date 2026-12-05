namespace SearchService.Domain.Enums;

public enum SearchCategory
{
    All,
    Projects,
    Blog,
    Skills,
    Technologies,
    Experience,
    Certifications,
    Recommendations,
    Pages,
    CareerMatrix,
    Community
}

public enum EntityType
{
    Project,
    Post,
    Skill,
    Experience,
    Page,
    Tech,
    Recommendation,
    Certification,
    CareerMatrix,
    Community
}

public enum Visibility
{
    Public,
    Private,
    Unpublished
}

public enum OutboxStatus
{
    Pending,
    Processing,
    Completed,
    Failed
}

public enum OutboxOperation
{
    Create,
    Update,
    Delete
}
