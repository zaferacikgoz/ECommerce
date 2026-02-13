using Microsoft.EntityFrameworkCore;
using ECommerce.Order.Application.Interfaces;

namespace ECommerce.Order.Infrastructure.Data;

public class IdempotencyStore : IIdempotencyStore
{
    private readonly OrderDbContext _context;

    public IdempotencyStore(OrderDbContext context)
    {
        _context = context;
    }

    public async Task<Guid?> TryGetExistingOrderIdAsync(string idempotencyKey, CancellationToken cancellationToken = default)
    {
        var record = await _context.IdempotencyRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.IdempotencyKey == idempotencyKey, cancellationToken);
        return record?.OrderId;
    }
}
