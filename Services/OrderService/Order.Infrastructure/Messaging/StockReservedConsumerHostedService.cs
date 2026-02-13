using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ECommerce.Order.Infrastructure.Messaging;

public class StockReservedConsumerHostedService : IHostedService
{
    private readonly StockReservedConsumer _consumer;
    private readonly ILogger<StockReservedConsumerHostedService> _logger;

    public StockReservedConsumerHostedService(
        StockReservedConsumer consumer,
        ILogger<StockReservedConsumerHostedService> logger)
    {
        _consumer = consumer;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            _consumer.Start();
            _logger.LogInformation("StockReservedConsumer (Order) başlatıldı");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "StockReservedConsumer başlatılamadı");
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
