using ECommerce.Shared.Contracts.Events;
using ECommerce.Shared.Messaging.Abstractions;
using ECommerce.Stock.Application.Interfaces;

namespace ECommerce.Stock.Infrastructure.Messaging;

public class OrderCreatedConsumer
{
    private readonly IMessageBus _bus;
    private readonly IOrderStockProcessor _processor;

    public OrderCreatedConsumer(
        IMessageBus bus,
        IOrderStockProcessor processor)
    {
        _bus = bus;
        _processor = processor;
    }

    public void Start()
    {
        _bus.Subscribe<OrderCreatedEvent>(async e =>
        {
            var (success, failedItems) = await _processor.ProcessAsync(e);
            if (success)
            {
                var reservedEvent = new OrderStockReservedEvent(e.OrderId, e.Email, e.Items.ToList(), e.PhoneNumber);
                await _bus.PublishAsync(reservedEvent);
            }
            else
            {
                var notFoundEvent = new OrderStockNotFoundEvent(e.OrderId, e.Email, failedItems!, e.PhoneNumber);
                await _bus.PublishAsync(notFoundEvent);
            }
        });
    }
}
