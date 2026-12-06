using ProfessionalNetworkService.Domain.Entities.Recommendations;

namespace ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;

public interface IRecommendationRepository
{
    Task<IEnumerable<Recommendation>> GetAllAsync(string? category = null, string? sort = null, int page = 1, int pageSize = 20);
    Task<RecommendationCounts> GetCountsAsync();
    Task<IEnumerable<Recommendation>> GetFeaturedAsync();
    Task<Recommendation?> GetByIdAsync(Guid id);
    Task<Recommendation> CreateAsync(Recommendation recommendation);
    Task<Recommendation> UpdateAsync(Recommendation recommendation);
    Task<bool> DeleteAsync(Guid id);
    Task<Recommendation> ApproveAsync(Guid id);
    Task<Recommendation> RejectAsync(Guid id);
    Task<IEnumerable<Recommendation>> GetByUserIdAsync(string userId);
    Task<int> GetTotalCountAsync(string? category = null);
}

public class RecommendationCounts
{
    public int All { get; set; }
    public int Work { get; set; }
    public int Projects { get; set; }
    public int Mentors { get; set; }
}
