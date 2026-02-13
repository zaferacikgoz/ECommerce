using ECommerce.Order.Application.Interfaces;
using ECommerce.Order.Domain.Enums;
using ECommerce.Shared.Contracts.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ECommerce.Order.Infrastructure.Messaging;

/// <summary>
/// Saga best practice: AwaitingStockReservation'da takılı kalan sagaları tamamlar (crash recovery).
/// Stock.Reserve idempotent olduğu için retry güvenli.
/// </summary>
public class SagaRecoveryHostedService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan StuckThreshold = TimeSpan.FromMinutes(2);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SagaRecoveryHostedService> _logger;

    public SagaRecoveryHostedService(IServiceScopeFactory scopeFactory, ILogger<SagaRecoveryHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("SagaRecoveryHostedService başlatıldı");
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RecoverStuckSagasAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Saga recovery döngüsünde hata");
            }
            await Task.Delay(Interval, stoppingToken);
        }
    }

    private async Task RecoverStuckSagasAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
        var stockReserve = scope.ServiceProvider.GetRequiredService<IStockReserveService>();

        var stuck = await repository.GetStuckSagaStatesAsync(OrderSagaStep.AwaitingStockReservation, StuckThreshold, cancellationToken);
        foreach (var saga in stuck)
        {
            try
            {
                var order = await repository.GetByIdAsync(saga.OrderId, cancellationToken);
                if (order == null || order.OrderStatus != OrderStatus.Pending)
                    continue;

                var items = await repository.GetOrderItemDtosAsync(saga.OrderId, cancellationToken);
                if (items.Count == 0)
                    continue;

                var (success, failedItems) = await stockReserve.ReserveAsync(
                    order.Id, order.Email, items, order.PhoneNumber, cancellationToken);

                if (success)
                {
                    order.MarkConfirmed();
                    var evt = new OrderStockReservedEvent(order.Id, order.Email, items, order.PhoneNumber);
                    await repository.UpdateWithOutboxAndSagaCompleteAsync(order, evt, order.Id, cancellationToken);
                    _logger.LogInformation("Saga recovery: OrderId={OrderId} tamamlandı", saga.OrderId);
                }
                else
                {
                    order.MarkRefundedAndCancelled("Stok hatası");
                    var evt = new OrderStockNotFoundEvent(order.Id, order.Email, failedItems!, order.PhoneNumber);
                    await repository.UpdateWithOutboxAndSagaCompleteAsync(order, evt, order.Id, cancellationToken);
                    _logger.LogInformation("Saga recovery: OrderId={OrderId} iptal edildi (stok yok)", saga.OrderId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Saga recovery başarısız: OrderId={OrderId}", saga.OrderId);
            }
        }
    }
}
