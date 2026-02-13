using ECommerce.Order.Application.Queries;

namespace ECommerce.Order.Application.Interfaces;

/// <summary>
/// CQRS Read side - Sadece okuma işlemleri. Yazma (Command) tarafı IOrderRepository kullanır.
/// </summary>
public interface IOrderReadRepository
{
    Task<OrderDetailDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
