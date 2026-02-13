using Microsoft.EntityFrameworkCore;
using ECommerce.Order.Application.Interfaces;
using ECommerce.Order.Application.Queries;

namespace ECommerce.Order.Infrastructure.Data;

/// <summary>
/// CQRS Read side - Sadece okuma, domain entity yüklemeden DTO projection.
/// </summary>
public class OrderReadRepository : IOrderReadRepository
{
    private readonly OrderDbContext _context;

    public OrderReadRepository(OrderDbContext context)
    {
        _context = context;
    }

    public async Task<OrderDetailDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var order = await _context.Orders
            .AsNoTracking()
            .Where(o => o.Id == id)
            .Select(o => new
            {
                o.Id,
                o.Email,
                o.PhoneNumber,
                o.CreatedAt,
                o.OrderStatus,
                o.PaymentStatus,
                o.CancellationReason
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (order == null)
            return null;

        var items = await _context.OrderItems
            .AsNoTracking()
            .Where(i => i.OrderId == id)
            .Select(i => new OrderItemDetailDto(i.ProductId, i.Quantity))
            .ToListAsync(cancellationToken);

        return new OrderDetailDto(
            order.Id,
            order.Email,
            order.PhoneNumber,
            order.CreatedAt,
            order.OrderStatus,
            order.PaymentStatus,
            order.CancellationReason,
            items);
    }
}
