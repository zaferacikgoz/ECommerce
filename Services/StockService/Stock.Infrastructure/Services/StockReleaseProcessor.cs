using ECommerce.Shared.Contracts.Events;
using ECommerce.Stock.Application.Interfaces;
using ECommerce.Stock.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Stock.Infrastructure.Services;

public class StockReleaseProcessor : IStockReleaseProcessor
{
    private readonly IDbContextFactory<StockDbContext> _contextFactory;

    public StockReleaseProcessor(IDbContextFactory<StockDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task<bool> ReleaseAsync(Guid orderId, IReadOnlyList<OrderItemDto> items, CancellationToken cancellationToken = default)
    {
        if (items.Count == 0)
            return true;

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var hasReservation = await context.StockReservations.AnyAsync(r => r.OrderId == orderId, cancellationToken);
            if (!hasReservation)
            {
                await transaction.CommitAsync(cancellationToken);
                return true; // Idempotent: zaten release edilmiş
            }

            var now = DateTime.UtcNow;
            foreach (var item in items)
            {
                await context.Database.ExecuteSqlRawAsync(
                    """
                    UPDATE "StockItems"
                    SET "Quantity" = "Quantity" + {0}, "UpdatedAt" = {1}
                    WHERE "ProductId" = {2}
                    """,
                    [item.Quantity, now, item.ProductId],
                    cancellationToken);
            }

            context.StockReservations.RemoveRange(await context.StockReservations.Where(r => r.OrderId == orderId).ToListAsync(cancellationToken));
            var processed = await context.ProcessedOrderEvents.FindAsync([orderId], cancellationToken);
            if (processed != null)
                context.ProcessedOrderEvents.Remove(processed);

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
