using MediatR;
using ECommerce.Order.Application.Commands;
using ECommerce.Order.Application.Exceptions;
using ECommerce.Order.Application.Interfaces;
using ECommerce.Order.Domain.Enums;
using ECommerce.Shared.Contracts.Events;

namespace ECommerce.Order.Application.Handlers;

/// <summary>
/// Tam saga orchestration (sync, best practice):
/// - Saga state persistence (recovery için)
/// - Stok yoksa sipariş iptal, Message="Stok hatası"
/// - Her adım atomik
/// </summary>
public class CreateOrderCommandHandler : IRequestHandler<CreateOrderCommand, CreateOrderResult>
{
    private const string StockErrorMessage = "Stok hatası";

    private readonly IOrderRepository _repository;
    private readonly IIdempotencyStore _idempotencyStore;
    private readonly IStockReserveService _stockReserveService;

    public CreateOrderCommandHandler(
        IOrderRepository repository,
        IIdempotencyStore idempotencyStore,
        IStockReserveService stockReserveService)
    {
        _repository = repository;
        _idempotencyStore = idempotencyStore;
        _stockReserveService = stockReserveService;
    }

    public async Task<CreateOrderResult> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey!.Trim();

        if (idempotencyKey != null)
        {
            var existing = await _idempotencyStore.TryGetExistingOrderIdAsync(idempotencyKey, cancellationToken);
            if (existing.HasValue)
            {
                var existingOrder = await _repository.GetByIdAsync(existing.Value, cancellationToken);
                return new CreateOrderResult(existing.Value, existingOrder?.OrderStatus ?? OrderStatus.Pending, existingOrder?.CancellationReason);
            }
        }

        var items = request.Items.Select(i => (i.ProductId, i.Quantity)).ToList();
        var order = new ECommerce.Order.Domain.Entities.Order(request.Email, items, request.PhoneNumber);

        try
        {
            await _repository.AddWithSagaAsync(order, OrderSagaStep.AwaitingStockReservation, idempotencyKey, cancellationToken);
        }
        catch (IdempotencyConflictException)
        {
            var existing = await _idempotencyStore.TryGetExistingOrderIdAsync(idempotencyKey!, cancellationToken);
            if (existing.HasValue)
            {
                var existingOrder = await _repository.GetByIdAsync(existing.Value, cancellationToken);
                return new CreateOrderResult(existing.Value, existingOrder?.OrderStatus ?? OrderStatus.Pending, existingOrder?.CancellationReason);
            }
            throw;
        }

        // Saga: Stok rezervasyonu (sync, timeout HttpClient'da)
        var eventItems = order.Items.Select(i => new OrderItemDto(i.ProductId, i.Quantity)).ToList();
        var (success, failedItems) = await _stockReserveService.ReserveAsync(
            order.Id, order.Email, eventItems, order.PhoneNumber, cancellationToken);

        if (success)
        {
            order.MarkConfirmed();
            var reservedEvt = new OrderStockReservedEvent(order.Id, order.Email, eventItems, order.PhoneNumber);
            await _repository.UpdateWithOutboxAndSagaCompleteAsync(order, reservedEvt, order.Id, cancellationToken);
            return new CreateOrderResult(order.Id, OrderStatus.Confirmed);
        }
        else
        {
            order.MarkRefundedAndCancelled(StockErrorMessage);
            var notFoundEvt = new OrderStockNotFoundEvent(order.Id, order.Email, failedItems!, order.PhoneNumber);
            await _repository.UpdateWithOutboxAndSagaCompleteAsync(order, notFoundEvt, order.Id, cancellationToken);
            return new CreateOrderResult(order.Id, OrderStatus.Cancelled, StockErrorMessage);
        }
    }
}
