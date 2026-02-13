namespace ECommerce.Order.Domain.Entities;

public class Order
{
    public Guid Id { get; private set; }
    public string Email { get; private set; } = null!;
    public string? PhoneNumber { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private readonly List<OrderItem> _items = [];
    public IReadOnlyList<OrderItem> Items => _items.AsReadOnly();

    private Order() { }

    public Order(string email, IReadOnlyList<(Guid ProductId, int Quantity)> items, string? phoneNumber = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        if (items == null || items.Count == 0)
            throw new ArgumentException("En az bir ürün gerekli.", nameof(items));

        Id = Guid.NewGuid();
        Email = email;
        PhoneNumber = phoneNumber;
        CreatedAt = DateTime.UtcNow;

        foreach (var (productId, quantity) in items)
        {
            _items.Add(new OrderItem(Id, productId, quantity));
        }
    }
}
