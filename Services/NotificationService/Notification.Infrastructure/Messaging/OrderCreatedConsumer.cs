using ECommerce.Shared.Contracts.Events;
using ECommerce.Shared.Messaging.Abstractions;
using ECommerce.Notification.Application.Handlers;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.Notification.Infrastructure.Messaging;

/// <summary>
/// OrderStockReservedEvent dinler - sadece stok başarıyla düşürüldüğünde bildirim gönderilir.
/// </summary>
public class OrderStockReservedConsumer
{
    private readonly IMessageBus _bus;
    private readonly IServiceScopeFactory _scopeFactory;

    public OrderStockReservedConsumer(
        IMessageBus bus,
        IServiceScopeFactory scopeFactory)
    {
        _bus = bus;
        _scopeFactory = scopeFactory;
    }

    public void Start()
    {
        _bus.Subscribe<OrderStockReservedEvent>(async e =>
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<SendOrderNotificationHandler>();
            await handler.HandleAsync(e);
        });
    }
}
