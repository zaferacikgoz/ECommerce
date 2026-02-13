using ECommerce.Shared.Contracts.Events;
using ECommerce.Shared.Messaging.Abstractions;
using ECommerce.Order.Application.Interfaces;
using ECommerce.Order.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.Order.Infrastructure.Messaging;

/// <summary>
/// Stock servisinden gelen StockReservationFailedEvent: İade + iptal, OrderStockNotFoundEvent yayınla, saga tamamla.
/// </summary>
public class StockReservationFailedConsumer
{
    private readonly IMessageBus _bus;
    private readonly IServiceScopeFactory _scopeFactory;

    public StockReservationFailedConsumer(IMessageBus bus, IServiceScopeFactory scopeFactory)
    {
        _bus = bus;
        _scopeFactory = scopeFactory;
    }

    public void Start()
    {
        _bus.Subscribe<StockReservationFailedEvent>(async e =>
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();

            var saga = await repository.GetSagaStateByOrderIdAsync(e.OrderId, CancellationToken.None);
            if (saga == null || saga.Step == OrderSagaStep.Completed)
                return;

            var order = await repository.GetByIdAsync(e.OrderId, CancellationToken.None);
            if (order == null)
                return;

            order.MarkRefundedAndCancelled("Stok hatası");
            var evt = new OrderStockNotFoundEvent(e.OrderId, e.Email, e.FailedItems, e.PhoneNumber);
            await repository.UpdateWithOutboxAndSagaCompleteAsync(order, evt, e.OrderId, CancellationToken.None);
        });
    }
}
