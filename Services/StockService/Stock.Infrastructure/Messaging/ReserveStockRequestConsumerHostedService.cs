using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ECommerce.Stock.Infrastructure.Messaging;

public class ReserveStockRequestConsumerHostedService : IHostedService
{
    private readonly ReserveStockRequestConsumer _consumer;
    private readonly ILogger<ReserveStockRequestConsumerHostedService> _logger;

    public ReserveStockRequestConsumerHostedService(
        ReserveStockRequestConsumer consumer,
        ILogger<ReserveStockRequestConsumerHostedService> logger)
    {
        _consumer = consumer;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            _consumer.Start();
            _logger.LogInformation("ReserveStockRequestConsumer (Stock) başlatıldı");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ReserveStockRequestConsumer başlatılamadı");
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
