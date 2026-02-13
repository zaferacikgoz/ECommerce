using ECommerce.Stock.Domain.Entities;

namespace ECommerce.Stock.Application.Interfaces;

public interface IStockRepository
{
    Task<StockItem?> GetByProductIdAsync(Guid productId);
    /// <summary>Verilen ProductId'lerden stokta bulunanları döner.</summary>
    Task<HashSet<Guid>> GetProductIdsExistsAsync(IReadOnlyList<Guid> productIds);
    Task<IReadOnlyList<StockItem>> GetAllAsync();
    Task AddAsync(StockItem item);
    Task UpdateAsync(StockItem item);
}
