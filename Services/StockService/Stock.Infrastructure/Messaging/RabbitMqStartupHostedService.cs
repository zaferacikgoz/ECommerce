using ECommerce.Shared.Contracts.Events;
using ECommerce.Shared.Messaging.Abstractions;
using RabbitMQ.Client;

namespace ECommerce.Stock.Infrastructure.Messaging;

/// <summary>
/// Uygulama başlarken RabbitMQ bağlantısını doğrular ve tüm kuyrukları oluşturur.
/// </summary>
public class RabbitMqStartupHostedService : IHostedService
{
    private readonly IConnection _connection;
    private readonly IMessageBus _messageBus;
    private readonly ILogger<RabbitMqStartupHostedService> _logger;

    public RabbitMqStartupHostedService(
        IConnection connection,
        IMessageBus messageBus,
        ILogger<RabbitMqStartupHostedService> logger)
    {
        _connection = connection;
        _messageBus = messageBus;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            var isOpen = _connection.IsOpen;
            _logger.LogInformation("RabbitMQ bağlantısı hazır. IsOpen={IsOpen}", isOpen);

            // Tüm kuyrukları önceden oluştur (dağıtık saga dahil)
            _messageBus.DeclareQueues(
                typeof(OrderCreatedEvent).Name,
                typeof(OrderStockReservedEvent).Name,
                typeof(OrderStockNotFoundEvent).Name,
                typeof(ReserveStockRequestEvent).Name,
                typeof(StockReservedEvent).Name,
                typeof(StockReservationFailedEvent).Name);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "RabbitMQ başlatılamadı");
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
