namespace SearchService.Domain.Entities;

public class PopularSearch
{
    public string Query { get; set; } = string.Empty;
    public int Count { get; set; }
}
