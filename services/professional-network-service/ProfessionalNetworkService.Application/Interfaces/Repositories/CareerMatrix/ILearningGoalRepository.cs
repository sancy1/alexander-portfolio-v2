using ProfessionalNetworkService.Domain.Entities.CareerMatrix;

namespace ProfessionalNetworkService.Application.Interfaces.Repositories.CareerMatrix;

public interface ILearningGoalRepository
{
    Task<IEnumerable<LearningGoal>> GetAllAsync();
    Task<LearningGoal?> GetByIdAsync(Guid id);
    Task<LearningGoal> CreateAsync(LearningGoal learningGoal);
    Task<LearningGoal> UpdateAsync(LearningGoal learningGoal);
    Task<bool> DeleteAsync(Guid id);
}
