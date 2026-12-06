using ProfessionalNetworkService.Application.Interfaces.Recommendations;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;
using ProfessionalNetworkService.Infrastructure.Services.Events;

namespace ProfessionalNetworkService.Infrastructure.Services.Recommendations;

public class RecommendationService : IRecommendationService
{
    private readonly IRecommendationRepository _recommendationRepository;
    private readonly IPersonRepository _personRepository;
    private readonly EventPublisher _eventPublisher;

    public RecommendationService(IRecommendationRepository recommendationRepository, IPersonRepository personRepository, EventPublisher eventPublisher)
    {
        _recommendationRepository = recommendationRepository;
        _personRepository = personRepository;
        _eventPublisher = eventPublisher;
    }

    public async Task<IEnumerable<Recommendation>> GetAllAsync(string? category = null, string? sort = null, int page = 1, int pageSize = 20)
    {
        return await _recommendationRepository.GetAllAsync(category, sort, page, pageSize);
    }

    public async Task<RecommendationCounts> GetCountsAsync()
    {
        return await _recommendationRepository.GetCountsAsync();
    }

    public async Task<IEnumerable<Recommendation>> GetFeaturedAsync()
    {
        return await _recommendationRepository.GetFeaturedAsync();
    }

    public async Task<Recommendation?> GetByIdAsync(Guid id)
    {
        return await _recommendationRepository.GetByIdAsync(id);
    }

    public async Task<Recommendation> CreateAsync(Recommendation recommendation)
    {
        var created = await _recommendationRepository.CreateAsync(recommendation);
        await _eventPublisher.PublishRecommendationEventAsync("recommendation", "created", created, created.Id);
        return created;
    }

    public async Task<Recommendation> UpdateAsync(Recommendation recommendation)
    {
        var updated = await _recommendationRepository.UpdateAsync(recommendation);
        await _eventPublisher.PublishRecommendationEventAsync("recommendation", "updated", updated, updated.Id);
        return updated;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var result = await _recommendationRepository.DeleteAsync(id);
        if (result)
        {
            await _eventPublisher.PublishRecommendationEventAsync("recommendation", "deleted", new { id }, id);
        }
        return result;
    }

    public async Task<Recommendation> ApproveAsync(Guid id)
    {
        var approved = await _recommendationRepository.ApproveAsync(id);
        await _eventPublisher.PublishRecommendationEventAsync("recommendation", "approved", approved, approved.Id);
        return approved;
    }

    public async Task<Recommendation> RejectAsync(Guid id)
    {
        var rejected = await _recommendationRepository.RejectAsync(id);
        await _eventPublisher.PublishRecommendationEventAsync("recommendation", "rejected", rejected, rejected.Id);
        return rejected;
    }

    public async Task<Recommendation> SubmitAsync(Recommendation recommendation, string userId)
    {
        recommendation.Status = "pending";
        recommendation.SubmittedByUserId = userId;
        var created = await _recommendationRepository.CreateAsync(recommendation);
        await _eventPublisher.PublishRecommendationEventAsync("recommendation", "submitted", created, created.Id);
        return created;
    }

    public async Task<IEnumerable<Recommendation>> GetByUserIdAsync(string userId)
    {
        return await _recommendationRepository.GetByUserIdAsync(userId);
    }

    public async Task<int> GetTotalCountAsync(string? category = null)
    {
        return await _recommendationRepository.GetTotalCountAsync(category);
    }
}
