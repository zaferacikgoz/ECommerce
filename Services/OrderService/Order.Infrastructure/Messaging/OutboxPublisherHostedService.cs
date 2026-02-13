using System.Text.Json;
using ECommerce.Order.Infrastructure.Data;
using ECommerce.Shared.Contracts.Events;
using ECommerce.Shared.Messaging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ECommerce.Order.Infrastructure.Messaging;

/// <summary>
/// Outbox tablosundaki işlenmemiş mesajları RabbitMQ'ya yayınlar.
/// FOR UPDATE SKIP LOCKED ile concurrent instance'larda aynı mesaj iki kez işlenmez.
/// </summary>
public class OutboxPublisherHostedService : BackgroundService
{
    private const int BatchSize = 10;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);
    private static readonly string InstanceId = CreateInstanceId();

    private static string CreateInstanceId()
    {
        var s = $"{Environment.MachineName}-{Guid.NewGuid():N}";
        return s.Length > 64 ? s[..64] : s;
    }
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxPublisherHostedService> _logger;

    public OutboxPublisherHostedService(
        IServiceScopeFactory scopeFactory,
        ILogger<OutboxPublisherHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("OutboxPublisher başlatıldı");
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublishPendingAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Outbox publish döngüsünde hata");
            }
            await Task.Delay(Interval, stoppingToken);
        }
    }

    private async Task PublishPendingAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var outboxStore = scope.ServiceProvider.GetRequiredService<IOutboxStore>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

        var messages = await outboxStore.ClaimBatchAsync(BatchSize, InstanceId, cancellationToken);
        foreach (var msg in messages)
        {
            try
            {
                if (msg.EventType == nameof(OrderStockReservedEvent))
                {
                    var evt = JsonSerializer.Deserialize<OrderStockReservedEvent>(msg.Payload, JsonOptions);
                    if (evt != null)
                    {
                        await bus.PublishAsync(evt, cancellationToken);
                        await outboxStore.MarkProcessedAsync(msg.Id, cancellationToken);
                        _logger.LogDebug("Outbox mesajı yayınlandı: {Id} ({EventType})", msg.Id, msg.EventType);
                    }
                }
                else if (msg.EventType == nameof(OrderStockNotFoundEvent))
                {
                    var evt = JsonSerializer.Deserialize<OrderStockNotFoundEvent>(msg.Payload, JsonOptions);
                    if (evt != null)
                    {
                        await bus.PublishAsync(evt, cancellationToken);
                        await outboxStore.MarkProcessedAsync(msg.Id, cancellationToken);
                        _logger.LogDebug("Outbox mesajı yayınlandı: {Id} ({EventType})", msg.Id, msg.EventType);
                    }
                }
                else if (msg.EventType == nameof(ReserveStockRequestEvent))
                {
                    var evt = JsonSerializer.Deserialize<ReserveStockRequestEvent>(msg.Payload, JsonOptions);
                    if (evt != null)
                    {
                        await bus.PublishAsync(evt, cancellationToken);
                        await outboxStore.MarkProcessedAsync(msg.Id, cancellationToken);
                        _logger.LogDebug("Outbox mesajı yayınlandı: {Id} ({EventType})", msg.Id, msg.EventType);
                    }
                }
                else
                {
                    _logger.LogWarning("Bilinmeyen event tipi: {EventType}", msg.EventType);
                    await outboxStore.MarkProcessedAsync(msg.Id, cancellationToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Outbox mesajı yayınlanamadı: {Id}", msg.Id);
            }
        }
    }
}
