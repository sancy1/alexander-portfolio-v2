using SearchService.Application.Interfaces.Repositories;
using SearchService.Application.Interfaces.Services;
using SearchService.Domain.Entities;

namespace SearchService.Infrastructure.Services;

public class ContentTypeService : IContentTypeService
{
    private readonly IContentTypeRepository _repository;

    public ContentTypeService(IContentTypeRepository repository)
    {
        _repository = repository;
    }

    public async Task<IEnumerable<SearchContentType>> GetAllAsync(bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        return await _repository.GetAllAsync(activeOnly, cancellationToken);
    }

    public async Task<SearchContentType?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _repository.GetByIdAsync(id, cancellationToken);
    }

    public async Task<SearchContentType> RegisterAsync(SearchContentType contentType, CancellationToken cancellationToken = default)
    {
        // Check if already exists
        var existing = await _repository.GetByServiceAndEntityAsync(
            contentType.ServiceName,
            contentType.EntityType,
            cancellationToken);

        if (existing != null)
        {
            // Update existing
            existing.Category = contentType.Category;
            existing.TypeLabel = contentType.TypeLabel;
            existing.IconKey = contentType.IconKey;
            existing.UrlPattern = contentType.UrlPattern;
            existing.IsActive = contentType.IsActive;
            existing.UpdatedAt = DateTime.UtcNow;

            await _repository.UpdateAsync(existing, cancellationToken);
            return existing;
        }

        // Create new
        await _repository.AddAsync(contentType, cancellationToken);
        return contentType;
    }

    public async Task UpdateAsync(SearchContentType contentType, CancellationToken cancellationToken = default)
    {
        await _repository.UpdateAsync(contentType, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _repository.DeleteAsync(id, cancellationToken);
    }

    public async Task<bool> ExistsAsync(string serviceName, string entityType, CancellationToken cancellationToken = default)
    {
        var existing = await _repository.GetByServiceAndEntityAsync(serviceName, entityType, cancellationToken);
        return existing != null;
    }
}
