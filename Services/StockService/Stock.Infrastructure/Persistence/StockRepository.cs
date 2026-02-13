using Microsoft.EntityFrameworkCore;
using ECommerce.Stock.Application.Interfaces;
using ECommerce.Stock.Domain.Entities;
using ECommerce.Stock.Infrastructure.Data;

namespace ECommerce.Stock.Infrastructure.Persistence;

public class StockRepository : IStockRepository
{
    private readonly IDbContextFactory<StockDbContext> _contextFactory;

    public StockRepository(IDbContextFactory<StockDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task<StockItem?> GetByProductIdAsync(Guid productId)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        return await context.StockItems.FirstOrDefaultAsync(x => x.ProductId == productId);
    }

    public async Task<HashSet<Guid>> GetProductIdsExistsAsync(IReadOnlyList<Guid> productIds)
    {
        if (productIds == null || productIds.Count == 0)
            return [];

        await using var context = await _contextFactory.CreateDbContextAsync();
        var exists = await context.StockItems
            .Where(s => productIds.Contains(s.ProductId))
            .Select(s => s.ProductId)
            .ToListAsync();
        return exists.ToHashSet();
    }

    public async Task<IReadOnlyList<StockItem>> GetAllAsync()
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        return await context.StockItems.OrderBy(x => x.CreatedAt).ToListAsync();
    }

    public async Task AddAsync(StockItem item)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        await context.StockItems.AddAsync(item);
        await context.SaveChangesAsync();
    }

    public async Task UpdateAsync(StockItem item)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        context.StockItems.Update(item);
        await context.SaveChangesAsync();
    }
}
