using ECommerce.Shared.Contracts.Events;

namespace ECommerce.Stock.Application.Interfaces;

/// <summary>
/// Saga compensation: Rezerve edilen stok geri konulur (idempotent).
/// </summary>
public interface IStockReleaseProcessor
{
    Task<bool> ReleaseAsync(Guid orderId, IReadOnlyList<OrderItemDto> items, CancellationToken cancellationToken = default);
}
