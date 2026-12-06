using Microsoft.EntityFrameworkCore;
using ProfessionalNetworkService.Application.Interfaces.Repositories.Events;
using ProfessionalNetworkService.Domain.Entities.Events;
using ProfessionalNetworkService.Infrastructure.Persistence;

namespace ProfessionalNetworkService.Infrastructure.Repositories.Events;

public class OutboxRepository : IOutboxRepository
{
    private readonly ProfessionalNetworkDbContext _context;

    public OutboxRepository(ProfessionalNetworkDbContext context)
    {
        _context = context;
    }

    public async Task<OutboxMessage> CreateAsync(OutboxMessage message)
    {
        message.Id = Guid.NewGuid();
        message.CreatedAt = DateTime.UtcNow;
        message.UpdatedAt = DateTime.UtcNow;
        message.Status = "pending";
        message.RetryCount = 0;
        message.MaxRetries = 3;
        message.DeliveryGuarantee = "at_least_once";
        message.Broker = "api";

        _context.OutboxMessages.Add(message);
        await _context.SaveChangesAsync();
        return message;
    }

    public async Task<IEnumerable<OutboxMessage>> GetPendingAsync(int limit)
    {
        return await _context.OutboxMessages
            .Where(m => m.Status == "pending" && m.RetryCount < m.MaxRetries)
            .OrderBy(m => m.CreatedAt)
            .Take(limit)
            .ToListAsync();
    }

    public async Task<OutboxMessage?> GetByEventIdAsync(Guid eventId)
    {
        return await _context.OutboxMessages
            .FirstOrDefaultAsync(m => m.EventId == eventId);
    }

    public async Task<bool> MarkAsSentAsync(Guid id)
    {
        var message = await _context.OutboxMessages.FindAsync(id);
        if (message == null) return false;

        message.Status = "sent";
        message.ProcessedAt = DateTime.UtcNow;
        message.PublishedAt = DateTime.UtcNow;
        message.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> MarkAsFailedAsync(Guid id, string error)
    {
        var message = await _context.OutboxMessages.FindAsync(id);
        if (message == null) return false;

        message.RetryCount++;
        message.LastError = error;
        message.UpdatedAt = DateTime.UtcNow;

        // Exponential backoff: 2^retryCount seconds, max 60 seconds
        var backoffSeconds = Math.Min(1 << message.RetryCount, 60);
        message.NextRetryAt = DateTime.UtcNow.AddSeconds(backoffSeconds);

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> MarkAsPermanentFailureAsync(Guid id, string error)
    {
        var message = await _context.OutboxMessages.FindAsync(id);
        if (message == null) return false;

        message.Status = "failed";
        message.LastError = error;
        message.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return true;
    }
}
