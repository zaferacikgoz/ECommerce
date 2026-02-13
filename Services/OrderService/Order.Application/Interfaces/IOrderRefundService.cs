using ECommerce.Shared.Contracts.Events;

namespace ECommerce.Order.Application.Interfaces;

/// <summary>
/// Saga compensation: Stok yetersiz olduğunda sipariş iptal edilir ve ödeme iade edilir.
/// </summary>
public interface IOrderRefundService
{
    Task RefundOrderAsync(OrderStockNotFoundEvent evt, CancellationToken cancellationToken = default);
}
