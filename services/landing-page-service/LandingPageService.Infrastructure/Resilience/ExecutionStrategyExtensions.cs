// filepath: LandingPageService.Infrastructure/Resilience/ExecutionStrategyExtensions.cs
// Purpose: Wraps a manual transaction in EF Core's retry execution strategy so
// the entire block (DB mutations + outbox write) can be safely retried on
// transient faults. Without this, EF Core throws:
//   "The configured execution strategy 'NpgsqlRetryingExecutionStrategy'
//    does not support user-initiated transactions."
//
// Usage:
//   await db.Database.ExecuteInResilientTransactionAsync(async () => {
//       db.Leads.Add(lead);
//       await db.SaveChangesAsync();
//   });

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace LandingPageService.Infrastructure.Resilience;

public static class ExecutionStrategyExtensions
{
    public static async Task ExecuteInResilientTransactionAsync(
        this DatabaseFacade database,
        Func<Task> operation,
        CancellationToken cancellationToken = default)
    {
        var strategy = database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await database.BeginTransactionAsync(cancellationToken);
            try
            {
                await operation();
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        });
    }
}