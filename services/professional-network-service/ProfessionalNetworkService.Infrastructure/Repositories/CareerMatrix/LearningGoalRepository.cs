using Microsoft.EntityFrameworkCore;
using ProfessionalNetworkService.Application.Interfaces.Repositories.CareerMatrix;
using ProfessionalNetworkService.Domain.Entities.CareerMatrix;
using ProfessionalNetworkService.Infrastructure.Persistence;

namespace ProfessionalNetworkService.Infrastructure.Repositories.CareerMatrix;

public class LearningGoalRepository : ILearningGoalRepository
{
    private readonly ProfessionalNetworkDbContext _context;

    public LearningGoalRepository(ProfessionalNetworkDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<LearningGoal>> GetAllAsync()
    {
        return await _context.LearningGoals
            .Where(lg => lg.IsActive)
            .OrderBy(lg => lg.SortOrder)
            .ToListAsync();
    }

    public async Task<LearningGoal?> GetByIdAsync(Guid id)
    {
        return await _context.LearningGoals.FindAsync(id);
    }

    public async Task<LearningGoal> CreateAsync(LearningGoal learningGoal)
    {
        learningGoal.Id = Guid.NewGuid();
        learningGoal.CreatedAt = DateTime.UtcNow;
        learningGoal.UpdatedAt = DateTime.UtcNow;
        _context.LearningGoals.Add(learningGoal);
        await _context.SaveChangesAsync();
        return learningGoal;
    }

    public async Task<LearningGoal> UpdateAsync(LearningGoal learningGoal)
    {
        learningGoal.UpdatedAt = DateTime.UtcNow;
        _context.LearningGoals.Update(learningGoal);
        await _context.SaveChangesAsync();
        return learningGoal;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var learningGoal = await _context.LearningGoals.FindAsync(id);
        if (learningGoal == null) return false;
        
        learningGoal.IsActive = false;
        learningGoal.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return true;
    }
}
