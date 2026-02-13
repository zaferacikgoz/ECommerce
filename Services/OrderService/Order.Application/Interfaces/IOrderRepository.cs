using ECommerce.Shared.Contracts.Events;
using OrderEntity = ECommerce.Order.Domain.Entities.Order;

namespace ECommerce.Order.Application.Interfaces;

/// <summary>
/// CQRS Write side - Sadece yazma işlemleri. Okuma (Query) tarafı IOrderReadRepository kullanır.
/// Domain aggregate yükleme (GetByIdAsync) sadece Command/Saga için - mutasyon gerektiğinde.
/// </summary>
public interface IOrderRepository
{
    Task AddAsync(OrderEntity order, CancellationToken cancellationToken = default);
    Task AddWithIdempotencyAsync(OrderEntity order, string idempotencyKey, CancellationToken cancellationToken = default);
    /// <summary>Saga best practice: Order + SagaState atomik kayıt (recovery için).</summary>
    Task AddWithSagaAsync(OrderEntity order, string sagaStep, string? idempotencyKey = null, CancellationToken cancellationToken = default);
    Task AddWithOutboxAsync(OrderEntity order, OrderCreatedEvent evt, string? idempotencyKey = null, CancellationToken cancellationToken = default);
    /// <summary>Dağıtık workflow: Sipariş + saga state + ReserveStockRequestEvent outbox (atomik).</summary>
    Task AddWithSagaAndOutboxAsync(OrderEntity order, string sagaStep, object outboxEvent, string? idempotencyKey = null, CancellationToken cancellationToken = default);
    Task<OrderEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task UpdateAsync(OrderEntity order, CancellationToken cancellationToken = default);
    /// <summary>Saga Orchestration: Order güncelle + event outbox'a ekle (atomik).</summary>
    Task UpdateWithOutboxAsync(OrderEntity order, object evt, CancellationToken cancellationToken = default);
    /// <summary>Dağıtık workflow: Order güncelle + outbox + saga state Completed (atomik).</summary>
    Task UpdateWithOutboxAndSagaCompleteAsync(OrderEntity order, object evt, Guid orderId, CancellationToken cancellationToken = default);
    Task<OrderSagaStateDto?> GetSagaStateByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OrderSagaStateDto>> GetStuckSagaStatesAsync(string step, TimeSpan olderThan, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OrderItemDto>> GetOrderItemDtosAsync(Guid orderId, CancellationToken cancellationToken = default);
}

public record OrderSagaStateDto(Guid OrderId, string Step, DateTime CreatedAt, DateTime UpdatedAt, int RetryCount);
