using ECommerce.Shared.Contracts.Events;
using OrderEntity = ECommerce.Order.Domain.Entities.Order;

namespace ECommerce.Order.Application.Interfaces;

public interface IOrderRepository
{
    Task AddAsync(OrderEntity order, CancellationToken cancellationToken = default);
    Task AddWithOutboxAsync(OrderEntity order, OrderCreatedEvent evt, string? idempotencyKey = null, CancellationToken cancellationToken = default);
}
