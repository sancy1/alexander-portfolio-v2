using Microsoft.EntityFrameworkCore;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Recommendations;
using ProfessionalNetworkService.Domain.Entities.Recommendations;
using ProfessionalNetworkService.Infrastructure.Persistence;

namespace ProfessionalNetworkService.Infrastructure.Repositories.Recommendations;

public class RecommendationRepository : IRecommendationRepository
{
    private readonly ProfessionalNetworkDbContext _context;

    public RecommendationRepository(ProfessionalNetworkDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Recommendation>> GetAllAsync(string? category = null, string? sort = null, int page = 1, int pageSize = 20)
    {
        var query = _context.Recommendations
            .Include(r => r.Person)
            .Where(r => r.Status == "approved");

        if (!string.IsNullOrEmpty(category) && category != "All")
        {
            query = query.Where(r => r.Category == category);
        }

        // Validate sort parameter
        var validSorts = new[] { "date_asc", "date_desc" };
        var sortValue = validSorts.Contains(sort) ? sort : "date_desc";

        query = sortValue switch
        {
            "date_asc" => query.OrderBy(r => r.CreatedAt),
            "date_desc" => query.OrderByDescending(r => r.CreatedAt),
            _ => query.OrderByDescending(r => r.CreatedAt)
        };

        // Apply pagination
        var skip = (page - 1) * pageSize;
        return await query.Skip(skip).Take(pageSize).ToListAsync();
    }

    public async Task<RecommendationCounts> GetCountsAsync()
    {
        var approvedQuery = _context.Recommendations.Where(r => r.Status == "approved");
        
        return new RecommendationCounts
        {
            All = await approvedQuery.CountAsync(),
            Work = await approvedQuery.CountAsync(r => r.Category == "Work"),
            Projects = await approvedQuery.CountAsync(r => r.Category == "Projects"),
            Mentors = await approvedQuery.CountAsync(r => r.Category == "Mentors")
        };
    }

    public async Task<int> GetTotalCountAsync(string? category = null)
    {
        var query = _context.Recommendations.Where(r => r.Status == "approved");
        
        if (!string.IsNullOrEmpty(category) && category != "All")
        {
            query = query.Where(r => r.Category == category);
        }
        
        return await query.CountAsync();
    }

    public async Task<IEnumerable<Recommendation>> GetFeaturedAsync()
    {
        return await _context.Recommendations
            .Include(r => r.Person)
            .Where(r => r.Status == "approved" && r.IsFeatured)
            .OrderByDescending(r => r.CreatedAt)
            .Take(2)
            .ToListAsync();
    }

    public async Task<Recommendation?> GetByIdAsync(Guid id)
    {
        return await _context.Recommendations
            .Include(r => r.Person)
            .FirstOrDefaultAsync(r => r.Id == id);
    }

    public async Task<Recommendation> CreateAsync(Recommendation recommendation)
    {
        recommendation.Id = Guid.NewGuid();
        recommendation.CreatedAt = DateTime.UtcNow;
        recommendation.UpdatedAt = DateTime.UtcNow;
        _context.Recommendations.Add(recommendation);
        await _context.SaveChangesAsync();
        return recommendation;
    }

    public async Task<Recommendation> UpdateAsync(Recommendation recommendation)
    {
        recommendation.UpdatedAt = DateTime.UtcNow;
        _context.Recommendations.Update(recommendation);
        await _context.SaveChangesAsync();
        return recommendation;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var recommendation = await _context.Recommendations.FindAsync(id);
        if (recommendation == null) return false;
        
        _context.Recommendations.Remove(recommendation);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<Recommendation> ApproveAsync(Guid id)
    {
        var recommendation = await _context.Recommendations.FindAsync(id);
        if (recommendation == null) throw new InvalidOperationException("Recommendation not found");
        
        recommendation.Status = "approved";
        recommendation.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return recommendation;
    }

    public async Task<Recommendation> RejectAsync(Guid id)
    {
        var recommendation = await _context.Recommendations.FindAsync(id);
        if (recommendation == null) throw new InvalidOperationException("Recommendation not found");
        
        recommendation.Status = "rejected";
        recommendation.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return recommendation;
    }

    public async Task<IEnumerable<Recommendation>> GetByUserIdAsync(string userId)
    {
        return await _context.Recommendations
            .Include(r => r.Person)
            .Where(r => r.SubmittedByUserId == userId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();
    }
}
