using ECommerce.Order.Application.Interfaces;
using ECommerce.Shared.Contracts.Events;
using ECommerce.Shared.Messaging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ECommerce.Order.Infrastructure.Messaging;

/// <summary>
/// Saga compensation consumer: OrderStockNotFoundEvent alındığında sipariş iptal edilir ve ödeme iade edilir.
/// </summary>
public class OrderStockNotFoundConsumer
{
    private readonly IMessageBus _bus;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OrderStockNotFoundConsumer> _logger;

    public OrderStockNotFoundConsumer(
        IMessageBus bus,
        IServiceScopeFactory scopeFactory,
        ILogger<OrderStockNotFoundConsumer> logger)
    {
        _bus = bus;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public void Start()
    {
        _bus.Subscribe<OrderStockNotFoundEvent>(async e =>
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var refundService = scope.ServiceProvider.GetRequiredService<IOrderRefundService>();
            await refundService.RefundOrderAsync(e);
        });
        _logger.LogInformation("OrderStockNotFoundConsumer başlatıldı (Saga compensation)");
    }
}
