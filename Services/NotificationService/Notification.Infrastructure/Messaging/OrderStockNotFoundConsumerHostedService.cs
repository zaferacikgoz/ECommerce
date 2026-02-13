namespace ECommerce.Notification.Infrastructure.Messaging;

public class OrderStockNotFoundConsumerHostedService : IHostedService
{
    private readonly OrderStockNotFoundConsumer _consumer;
    private readonly ILogger<OrderStockNotFoundConsumerHostedService> _logger;

    public OrderStockNotFoundConsumerHostedService(
        OrderStockNotFoundConsumer consumer,
        ILogger<OrderStockNotFoundConsumerHostedService> logger)
    {
        _consumer = consumer;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            _consumer.Start();
            _logger.LogInformation("OrderStockNotFoundConsumer (Notification) başlatıldı");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "OrderStockNotFoundConsumer başlatılamadı");
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
