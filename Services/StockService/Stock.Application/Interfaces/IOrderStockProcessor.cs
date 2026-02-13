using ECommerce.Shared.Contracts.Events;

namespace ECommerce.Stock.Application.Interfaces;

/// <summary>Idempotent sipariş stok işleme. Tek transaction, duplicate event'lerde güvenli.</summary>
public interface IOrderStockProcessor
{
    Task<(bool Success, List<OrderItemDto>? FailedItems)> ProcessAsync(OrderCreatedEvent evt, CancellationToken cancellationToken = default);
}
