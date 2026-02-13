using ECommerce.Shared.Contracts.Events;

namespace ECommerce.Order.Application.Interfaces;

/// <summary>
/// Saga compensation: Stok geri koyma (Stock API HTTP çağrısı).
/// </summary>
public interface IStockReleaseService
{
    Task ReleaseAsync(Guid orderId, IReadOnlyList<OrderItemDto> items, CancellationToken cancellationToken = default);
}
