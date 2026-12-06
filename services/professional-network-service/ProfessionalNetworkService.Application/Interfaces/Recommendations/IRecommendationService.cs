using ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;

namespace ProfessionalNetworkService.Application.Interfaces.Recommendations;

public interface IRecommendationService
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
    Task<Recommendation> SubmitAsync(Recommendation recommendation, string userId);
    Task<IEnumerable<Recommendation>> GetByUserIdAsync(string userId);
    Task<int> GetTotalCountAsync(string? category = null);
}
