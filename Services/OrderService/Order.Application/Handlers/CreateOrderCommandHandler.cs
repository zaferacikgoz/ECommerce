using MediatR;
using ECommerce.Order.Application.Commands;
using ECommerce.Order.Application.Exceptions;
using ECommerce.Order.Application.Interfaces;
using ECommerce.Shared.Contracts.Events;

namespace ECommerce.Order.Application.Handlers;

/// <summary>
/// Dağıtık workflow orchestrator: Sipariş oluşturur ve saga state ile ReserveStockRequestEvent yayınlar.
/// Stok rezervasyonu Stock servisi tarafından event-driven yapılır; cevap StockReservedEvent / StockReservationFailedEvent ile gelir.
/// </summary>
public class CreateOrderCommandHandler : IRequestHandler<CreateOrderCommand, Guid>
{
    private const string SagaStepAwaitingStock = "AwaitingStockReservation";

    private readonly IOrderRepository _repository;
    private readonly IIdempotencyStore _idempotencyStore;

    public CreateOrderCommandHandler(
        IOrderRepository repository,
        IIdempotencyStore idempotencyStore)
    {
        _repository = repository;
        _idempotencyStore = idempotencyStore;
    }

    public async Task<Guid> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey!.Trim();

        if (idempotencyKey != null)
        {
            var existing = await _idempotencyStore.TryGetExistingOrderIdAsync(idempotencyKey, cancellationToken);
            if (existing.HasValue)
                return existing.Value;
        }

        var items = request.Items.Select(i => (i.ProductId, i.Quantity)).ToList();
        var order = new ECommerce.Order.Domain.Entities.Order(request.Email, items, request.PhoneNumber);
        var eventItems = order.Items.Select(i => new OrderItemDto(i.ProductId, i.Quantity)).ToList();
        var reserveEvt = new ReserveStockRequestEvent(order.Id, order.Email, eventItems, order.PhoneNumber);

        try
        {
            await _repository.AddWithSagaAndOutboxAsync(order, SagaStepAwaitingStock, reserveEvt, idempotencyKey, cancellationToken);
        }
        catch (IdempotencyConflictException)
        {
            var existing = await _idempotencyStore.TryGetExistingOrderIdAsync(idempotencyKey!, cancellationToken);
            if (existing.HasValue)
                return existing.Value;
            throw;
        }

        return order.Id;
    }
}
