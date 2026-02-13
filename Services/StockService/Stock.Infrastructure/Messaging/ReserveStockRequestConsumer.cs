using ECommerce.Shared.Contracts.Events;
using ECommerce.Shared.Messaging.Abstractions;
using ECommerce.Stock.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.Stock.Infrastructure.Messaging;

/// <summary>
/// Order → Stock: ReserveStockRequestEvent tüketir, stok rezerve eder, StockReservedEvent veya StockReservationFailedEvent yayınlar.
/// </summary>
public class ReserveStockRequestConsumer
{
    private readonly IMessageBus _bus;
    private readonly IServiceScopeFactory _scopeFactory;

    public ReserveStockRequestConsumer(IMessageBus bus, IServiceScopeFactory scopeFactory)
    {
        _bus = bus;
        _scopeFactory = scopeFactory;
    }

    public void Start()
    {
        _bus.Subscribe<ReserveStockRequestEvent>(async e =>
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<IOrderStockProcessor>();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

            var evt = new OrderCreatedEvent(e.OrderId, e.Email, e.Items.ToList(), e.PhoneNumber);
            var (success, failedItems) = await processor.ProcessAsync(evt);

            if (success)
            {
                var reservedEvt = new StockReservedEvent(e.OrderId, e.Email, e.Items, e.PhoneNumber);
                await bus.PublishAsync(reservedEvt);
            }
            else
            {
                var failedEvt = new StockReservationFailedEvent(e.OrderId, e.Email, failedItems!, e.PhoneNumber);
                await bus.PublishAsync(failedEvt);
            }
        });
    }
}
