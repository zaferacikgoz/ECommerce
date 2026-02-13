using ECommerce.Shared.Contracts.Events;
using ECommerce.Shared.Messaging.Abstractions;
using ECommerce.Order.Application.Interfaces;
using ECommerce.Order.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.Order.Infrastructure.Messaging;

/// <summary>
/// Stock servisinden gelen StockReservedEvent: Sipariş onayla, OrderStockReservedEvent yayınla, saga tamamla.
/// </summary>
public class StockReservedConsumer
{
    private readonly IMessageBus _bus;
    private readonly IServiceScopeFactory _scopeFactory;

    public StockReservedConsumer(IMessageBus bus, IServiceScopeFactory scopeFactory)
    {
        _bus = bus;
        _scopeFactory = scopeFactory;
    }

    public void Start()
    {
        _bus.Subscribe<StockReservedEvent>(async e =>
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();

            var saga = await repository.GetSagaStateByOrderIdAsync(e.OrderId, CancellationToken.None);
            if (saga == null || saga.Step == OrderSagaStep.Completed)
                return; // Zaten işlendi veya saga yok

            var order = await repository.GetByIdAsync(e.OrderId, CancellationToken.None);
            if (order == null)
                return;

            order.MarkConfirmed();
            var evt = new OrderStockReservedEvent(e.OrderId, e.Email, e.Items, e.PhoneNumber);
            await repository.UpdateWithOutboxAndSagaCompleteAsync(order, evt, e.OrderId, CancellationToken.None);
        });
    }
}
