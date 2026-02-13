using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ECommerce.Order.Infrastructure.Messaging;

public class StockReservationFailedConsumerHostedService : IHostedService
{
    private readonly StockReservationFailedConsumer _consumer;
    private readonly ILogger<StockReservationFailedConsumerHostedService> _logger;

    public StockReservationFailedConsumerHostedService(
        StockReservationFailedConsumer consumer,
        ILogger<StockReservationFailedConsumerHostedService> logger)
    {
        _consumer = consumer;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            _consumer.Start();
            _logger.LogInformation("StockReservationFailedConsumer (Order) başlatıldı");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "StockReservationFailedConsumer başlatılamadı");
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
