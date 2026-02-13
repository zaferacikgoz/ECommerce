namespace ECommerce.Order.Application.Interfaces;

public interface IProductService
{
    Task<bool> ExistsAsync(Guid productId);
    /// <summary>Stokta bulunmayan ProductId listesini döner.</summary>
    Task<IReadOnlyList<Guid>> GetInvalidProductIdsAsync(IReadOnlyList<Guid> productIds);
}
