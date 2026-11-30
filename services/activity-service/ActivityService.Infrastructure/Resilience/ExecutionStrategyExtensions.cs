// File: ActivityService.Infrastructure/Resilience/ExecutionStrategyExtensions.cs
// Purpose: Wraps a manual transaction in EF Core's retry execution strategy.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace ActivityService.Infrastructure.Resilience;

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
