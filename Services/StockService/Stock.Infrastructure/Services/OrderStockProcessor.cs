using ECommerce.Shared.Contracts.Events;
using ECommerce.Stock.Application.Interfaces;
using ECommerce.Stock.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ECommerce.Stock.Infrastructure.Services;

public class OrderStockProcessor : IOrderStockProcessor
{
    private readonly IDbContextFactory<StockDbContext> _contextFactory;
    private readonly ILogger<OrderStockProcessor> _logger;
    private readonly int _defaultStockQuantity;

    public OrderStockProcessor(
        IDbContextFactory<StockDbContext> contextFactory,
        ILogger<OrderStockProcessor> logger,
        int defaultStockQuantity = 100)
    {
        _contextFactory = contextFactory;
        _logger = logger;
        _defaultStockQuantity = defaultStockQuantity;
    }

    public async Task<(bool Success, List<OrderItemDto>? FailedItems)> ProcessAsync(OrderCreatedEvent evt, CancellationToken cancellationToken = default)
    {
        if (evt.Items.Count == 0)
            return (true, null);

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            // Idempotency: Bu OrderId daha önce işlendi mi?
            var alreadyProcessed = await context.ProcessedOrderEvents
                .AnyAsync(e => e.OrderId == evt.OrderId, cancellationToken);
            if (alreadyProcessed)
            {
                _logger.LogInformation("OrderId={OrderId} zaten işlendi (idempotent)", evt.OrderId);
                await transaction.CommitAsync(cancellationToken);
                return (true, null);
            }

            var failedItems = new List<OrderItemDto>();
            var now = DateTime.UtcNow;

            // Önce yoksa varsayılan stok oluştur
            foreach (var orderItem in evt.Items)
            {
                var exists = await context.StockItems
                    .AnyAsync(s => s.ProductId == orderItem.ProductId, cancellationToken);
                if (!exists)
                {
                    context.StockItems.Add(new Domain.Entities.StockItem(
                        orderItem.ProductId,
                        $"SKU-{orderItem.ProductId:N}"[..20],
                        _defaultStockQuantity));
                    _logger.LogInformation("Yeni ürün için varsayılan stok oluşturuldu: ProductId={ProductId}", orderItem.ProductId);
                }
            }
            await context.SaveChangesAsync(cancellationToken);

            // Atomik stok düşürme - race condition önlenir (UPDATE ... WHERE Quantity >= @qty)
            foreach (var orderItem in evt.Items)
            {
                var rowsAffected = await context.Database.ExecuteSqlRawAsync(
                    """
                    UPDATE "StockItems"
                    SET "Quantity" = "Quantity" - {0}, "UpdatedAt" = {1}
                    WHERE "ProductId" = {2} AND "Quantity" >= {0}
                    """,
                    [orderItem.Quantity, now, orderItem.ProductId],
                    cancellationToken);

                if (rowsAffected == 0)
                {
                    var current = await context.StockItems
                        .Where(s => s.ProductId == orderItem.ProductId)
                        .Select(s => s.Quantity)
                        .FirstOrDefaultAsync(cancellationToken);
                    _logger.LogWarning("Yetersiz stok (atomik update). ProductId={ProductId}, Mevcut={Current}, İstenen={Requested}",
                        orderItem.ProductId, current, orderItem.Quantity);
                    failedItems.Add(orderItem);
                }
            }

            if (failedItems.Count > 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return (false, failedItems);
            }

            context.ProcessedOrderEvents.Add(new ProcessedOrderEvent
            {
                OrderId = evt.OrderId,
                ProcessedAt = DateTime.UtcNow
            });

            foreach (var item in evt.Items)
            {
                context.StockReservations.Add(new StockReservation
                {
                    OrderId = evt.OrderId,
                    ProductId = item.ProductId,
                    Quantity = item.Quantity
                });
            }

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return (true, null);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
