namespace ECommerce.Notification.Infrastructure.Messaging;

public class OrderStockReservedConsumerHostedService : IHostedService
{
    private readonly OrderStockReservedConsumer _consumer;
    private readonly ILogger<OrderStockReservedConsumerHostedService> _logger;

    public OrderStockReservedConsumerHostedService(
        OrderStockReservedConsumer consumer,
        ILogger<OrderStockReservedConsumerHostedService> logger)
    {
        _consumer = consumer;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            _consumer.Start();
            _logger.LogInformation("OrderStockReservedConsumer (Notification) başlatıldı");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "OrderStockReservedConsumer başlatılamadı");
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
