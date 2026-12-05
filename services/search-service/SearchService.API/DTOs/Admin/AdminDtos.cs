namespace SearchService.API.DTOs.Admin;

public class IndexingHealthResponse
{
    public int TotalDocuments { get; set; }
    public Dictionary<string, int> DocumentsByCategory { get; set; } = new();
    public int PendingOutboxMessages { get; set; }
    public int FailedOutboxMessages { get; set; }
    public DateTime? LastReconciliation { get; set; }
    public DateTime? LastSuccessfulIndexing { get; set; }
}

public class ReindexRequest
{
    public string? Category { get; set; }
    public string? EntityType { get; set; }
    public Guid? EntityId { get; set; }
}
