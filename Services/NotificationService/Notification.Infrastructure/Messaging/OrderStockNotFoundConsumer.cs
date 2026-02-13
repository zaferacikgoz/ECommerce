using ECommerce.Shared.Contracts.Events;
using ECommerce.Shared.Messaging.Abstractions;
using ECommerce.Notification.Application.Handlers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.Notification.Infrastructure.Messaging;

public class OrderStockNotFoundConsumer
{
    private readonly IMessageBus _bus;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;

    public OrderStockNotFoundConsumer(
        IMessageBus bus,
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration)
    {
        _bus = bus;
        _scopeFactory = scopeFactory;
        _configuration = configuration;
    }

    public void Start()
    {
        _bus.Subscribe<OrderStockNotFoundEvent>(async e =>
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<SendStockNotFoundNotificationHandler>();
            var internalEmail = _configuration["InternalNotification:Email"] ?? "";
            var internalPhone = _configuration["InternalNotification:Phone"] ?? "";
            await handler.HandleAsync(e, internalEmail, internalPhone);
        });
    }
}
