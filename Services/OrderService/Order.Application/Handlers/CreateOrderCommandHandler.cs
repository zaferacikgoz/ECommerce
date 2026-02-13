using MediatR;
using ECommerce.Order.Application.Commands;
using ECommerce.Order.Application.Exceptions;
using ECommerce.Order.Application.Interfaces;
using ECommerce.Shared.Contracts.Events;

namespace ECommerce.Order.Application.Handlers;

/// <summary>
/// Saga Orchestrator: Sipariş oluşturma akışını merkezi olarak yönetir.
/// 1. Sipariş oluştur (Pending)
/// 2. Stock API'den stok rezerve et (sync)
/// 3a. Başarılı → Sipariş onayla, OrderStockReservedEvent yayınla
/// 3b. Başarısız → İade + iptal, OrderStockNotFoundEvent yayınla
/// </summary>
public class CreateOrderCommandHandler : IRequestHandler<CreateOrderCommand, Guid>
{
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

        try
        {
            if (idempotencyKey != null)
                await _repository.AddWithIdempotencyAsync(order, idempotencyKey, cancellationToken);
            else
                await _repository.AddAsync(order, cancellationToken);
        }
        catch (IdempotencyConflictException)
        {
            var existing = await _idempotencyStore.TryGetExistingOrderIdAsync(idempotencyKey!, cancellationToken);
            if (existing.HasValue)
                return existing.Value;
            throw;
        }

        // Saga Step 2: Stok rezervasyonu (orchestrator koordine eder)
        var eventItems = order.Items.Select(i => new OrderItemDto(i.ProductId, i.Quantity)).ToList();
        var (success, failedItems) = await _stockReserveService.ReserveAsync(
            order.Id, order.Email, eventItems, order.PhoneNumber, cancellationToken);

        // Saga Step 3a/3b: Compensate veya Confirm
        if (success)
        {
            order.MarkConfirmed();
            var reservedEvt = new OrderStockReservedEvent(order.Id, order.Email, eventItems, order.PhoneNumber);
            await _repository.UpdateWithOutboxAsync(order, reservedEvt, cancellationToken);
        }
        else
        {
            order.MarkRefundedAndCancelled();
            var notFoundEvt = new OrderStockNotFoundEvent(order.Id, order.Email, failedItems!, order.PhoneNumber);
            await _repository.UpdateWithOutboxAsync(order, notFoundEvt, cancellationToken);
        }

        return order.Id;
    }
}
