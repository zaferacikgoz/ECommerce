using ECommerce.Shared.Contracts.Events;

namespace ECommerce.Order.Application.Interfaces;

/// <summary>
/// Stok rezervasyonu (sync saga orchestration - Stock API HTTP çağrısı).
/// </summary>
public interface IStockReserveService
{
    Task<(bool Success, IReadOnlyList<OrderItemDto>? FailedItems)> ReserveAsync(
        Guid orderId,
        string email,
        IReadOnlyList<OrderItemDto> items,
        string? phoneNumber,
        CancellationToken cancellationToken = default);
}
