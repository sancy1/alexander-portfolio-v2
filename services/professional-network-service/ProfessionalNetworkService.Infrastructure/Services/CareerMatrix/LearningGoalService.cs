using ProfessionalNetworkService.Application.Interfaces.CareerMatrix;
using ProfessionalNetworkService.Application.Interfaces.Repositories.CareerMatrix;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;
using ProfessionalNetworkService.Infrastructure.Services.Events;

namespace ProfessionalNetworkService.Infrastructure.Services.CareerMatrix;

public class LearningGoalService : ILearningGoalService
{
    private readonly ILearningGoalRepository _learningGoalRepository;
    private readonly EventPublisher _eventPublisher;

    public LearningGoalService(ILearningGoalRepository learningGoalRepository, EventPublisher eventPublisher)
    {
        _learningGoalRepository = learningGoalRepository;
        _eventPublisher = eventPublisher;
    }

    public async Task<IEnumerable<LearningGoal>> GetAllAsync()
    {
        return await _learningGoalRepository.GetAllAsync();
    }

    public async Task<LearningGoal?> GetByIdAsync(Guid id)
    {
        return await _learningGoalRepository.GetByIdAsync(id);
    }

    public async Task<LearningGoal> CreateAsync(LearningGoal learningGoal)
    {
        var created = await _learningGoalRepository.CreateAsync(learningGoal);
        await _eventPublisher.PublishCareerMatrixEventAsync("learning-goal", "created", created, created.Id);
        return created;
    }

    public async Task<LearningGoal> UpdateAsync(LearningGoal learningGoal)
    {
        var updated = await _learningGoalRepository.UpdateAsync(learningGoal);
        await _eventPublisher.PublishCareerMatrixEventAsync("learning-goal", "updated", updated, updated.Id);
        return updated;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var result = await _learningGoalRepository.DeleteAsync(id);
        if (result)
        {
            await _eventPublisher.PublishCareerMatrixEventAsync("learning-goal", "deleted", new { id }, id);
        }
        return result;
    }
}
