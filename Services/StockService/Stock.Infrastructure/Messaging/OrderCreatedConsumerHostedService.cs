namespace ECommerce.Stock.Infrastructure.Messaging;

public class OrderCreatedConsumerHostedService : IHostedService
{
    private readonly OrderCreatedConsumer _consumer;
    private readonly ILogger<OrderCreatedConsumerHostedService> _logger;

    public OrderCreatedConsumerHostedService(
        OrderCreatedConsumer consumer,
        ILogger<OrderCreatedConsumerHostedService> logger)
    {
        _consumer = consumer;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        // IConnection Polly retry ile kayıtlı, consumer başlatılıyor
        try
        {
            _consumer.Start();
            _logger.LogInformation("OrderCreatedConsumer başlatıldı");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "OrderCreatedConsumer başlatılamadı");
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
