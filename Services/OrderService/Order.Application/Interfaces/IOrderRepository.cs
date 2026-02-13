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
    Task AddWithOutboxAsync(OrderEntity order, OrderCreatedEvent evt, string? idempotencyKey = null, CancellationToken cancellationToken = default);
    Task<OrderEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task UpdateAsync(OrderEntity order, CancellationToken cancellationToken = default);
    /// <summary>Saga Orchestration: Order güncelle + event outbox'a ekle (atomik).</summary>
    Task UpdateWithOutboxAsync(OrderEntity order, object evt, CancellationToken cancellationToken = default);
}
