using ECommerce.Order.Application.Interfaces;
using ECommerce.Shared.Contracts.Events;
using Microsoft.Extensions.Logging;

namespace ECommerce.Order.Infrastructure.Services;

public class OrderRefundService : IOrderRefundService
{
    private readonly IOrderRepository _repository;
    private readonly ILogger<OrderRefundService> _logger;

    public OrderRefundService(IOrderRepository repository, ILogger<OrderRefundService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task RefundOrderAsync(OrderStockNotFoundEvent evt, CancellationToken cancellationToken = default)
    {
        var order = await _repository.GetByIdAsync(evt.OrderId, cancellationToken);
        if (order == null)
        {
            _logger.LogWarning("OrderStockNotFoundEvent: OrderId={OrderId} bulunamadı, iade atlanıyor", evt.OrderId);
            return;
        }

        order.MarkRefundedAndCancelled();
        await _repository.UpdateAsync(order, cancellationToken);
        _logger.LogInformation("Saga compensation: OrderId={OrderId} iptal edildi, ödeme iade edildi (stok yetersiz)", evt.OrderId);
    }
}
