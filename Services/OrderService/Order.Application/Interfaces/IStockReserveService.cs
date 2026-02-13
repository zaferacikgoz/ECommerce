using ECommerce.Shared.Contracts.Events;

namespace ECommerce.Order.Application.Interfaces;

/// <summary>
/// Saga Orchestration: Stock API'den stok rezervasyonu (sync).
/// </summary>
public interface IStockReserveService
{
    /// <summary>
    /// Stok rezerve eder. Success=true ise stok düşürüldü, false ise FailedItems dolu.
    /// </summary>
    Task<(bool Success, IReadOnlyList<OrderItemDto>? FailedItems)> ReserveAsync(
        Guid orderId,
        string email,
        IReadOnlyList<OrderItemDto> items,
        string? phoneNumber,
        CancellationToken cancellationToken = default);
}
