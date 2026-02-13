namespace ECommerce.Stock.Domain.Entities;

public class StockItem
{
    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public string Sku { get; private set; } = null!;
    public int Quantity { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private StockItem() { }

    public StockItem(Guid productId, string sku, int quantity)
    {
        Id = Guid.NewGuid();
        ProductId = productId;
        Sku = sku;
        Quantity = quantity;
        CreatedAt = DateTime.UtcNow;
    }

    public void Decrease(int amount)
    {
        if (Quantity < amount)
            throw new InvalidOperationException("Not enough stock");

        Quantity -= amount;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Increase(int amount)
    {
        Quantity += amount;
        UpdatedAt = DateTime.UtcNow;
    }
}
