// File: services/auth-service/AuthService.Infrastructure/Persistence/Repositories/OutboxRepository.cs
// Purpose: Repository implementation for outbox message operations
// Layer: Infrastructure

using Microsoft.EntityFrameworkCore;
using AuthService.Application.Interfaces.Persistence;
using AuthService.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AuthService.Infrastructure.Persistence.Repositories;

public class OutboxRepository : IOutboxRepository
{
    private readonly AppDbContext _context;

    public OutboxRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(OutboxMessage message)
    {
        await _context.OutboxMessages.AddAsync(message);
    }

    public async Task<List<OutboxMessage>> GetUnprocessedMessagesAsync(int maxCount = 10)
    {
        // 👇 FIX: Removed hardcoded retry check. This matches your 'IX_OutboxMessages_Unprocessed' index perfectly
        // and allows the OutboxProcessorService to catch messages matching its configured max retry limit.
        return await _context.OutboxMessages
            .Where(m => m.ProcessedAt == null)
            .OrderBy(m => m.CreatedAt)
            .Take(maxCount)
            .ToListAsync();
    }

    public async Task UpdateAsync(OutboxMessage message)
    {
        _context.OutboxMessages.Update(message);
        await Task.CompletedTask;
    }

    public async Task<int> GetPendingCountAsync()
    {
        // 👇 FIX: Aligned to search all unprocessed rows to match your processing parameters cleanly
        return await _context.OutboxMessages
            .CountAsync(m => m.ProcessedAt == null);
    }

    public async Task CleanupProcessedMessagesAsync(int daysToKeep = 7)
    {
        // 👇 FIX: Enforced clean, explicit DateTime handling for Neon PostgreSQL timezone safety
        var cutoffDate = DateTime.UtcNow.AddDays(-daysToKeep);
        var oldMessages = await _context.OutboxMessages
            .Where(m => m.ProcessedAt != null && m.ProcessedAt < cutoffDate)
            .Take(1000)
            .ToListAsync();
        
        _context.OutboxMessages.RemoveRange(oldMessages);
    }

    public async Task MarkMessagesAsProcessedAsync(List<Guid> messageIds)
    {
        var messages = await _context.OutboxMessages
            .Where(m => messageIds.Contains(m.Id))
            .ToListAsync();

        foreach (var message in messages)
        {
            message.ProcessedAt = DateTime.UtcNow;
        }

        _context.OutboxMessages.UpdateRange(messages);
    }

    public async Task<List<OutboxMessage>> GetUnprocessedForConsumerAsync(string consumerId, int maxCount = 10)
    {
        // Per-consumer visibility: a message is pending for this consumer until
        // THIS consumer has a processed consumer-tracking row for it. The legacy
        // global ProcessedAt flag is intentionally NOT consulted — notification's
        // global ack must not hide events from blog-service and vice versa.
        return await _context.OutboxMessages
            .Where(m => !_context.OutboxMessageConsumers
                .Any(c => c.OutboxMessageId == m.Id
                       && c.ConsumerId == consumerId
                       && c.ProcessedAt != null))
            .OrderBy(m => m.CreatedAt)
            .Take(maxCount)
            .ToListAsync();
    }

    public async Task MarkForConsumerAsync(List<Guid> messageIds, string consumerId)
    {
        var now = DateTime.UtcNow;

        var existing = await _context.OutboxMessageConsumers
            .Where(c => messageIds.Contains(c.OutboxMessageId) && c.ConsumerId == consumerId)
            .ToListAsync();

        var existingIds = existing.Select(c => c.OutboxMessageId).ToHashSet();

        foreach (var row in existing)
        {
            if (row.ProcessedAt == null)
            {
                row.ProcessedAt = now;
            }
        }

        foreach (var messageId in messageIds.Where(id => !existingIds.Contains(id)))
        {
            _context.OutboxMessageConsumers.Add(new OutboxMessageConsumer
            {
                Id = Guid.NewGuid(),
                OutboxMessageId = messageId,
                ConsumerId = consumerId,
                ProcessedAt = now,
                CreatedAt = now
            });
        }
    }
}
