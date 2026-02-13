using ECommerce.Order.Domain.Enums;

namespace ECommerce.Order.Domain.Entities;

public class Order
{
    public Guid Id { get; private set; }
    public string Email { get; private set; } = null!;
    public string? PhoneNumber { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public OrderStatus OrderStatus { get; private set; }
    public PaymentStatus PaymentStatus { get; private set; }
    public string? CancellationReason { get; private set; }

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
        OrderStatus = OrderStatus.Pending;
        PaymentStatus = PaymentStatus.Charged;

        foreach (var (productId, quantity) in items)
        {
            _items.Add(new OrderItem(Id, productId, quantity));
        }
    }

    /// <summary>
    /// Saga orchestration: Stok rezerve edildiğinde sipariş onaylanır.
    /// </summary>
    public void MarkConfirmed()
    {
        if (OrderStatus != OrderStatus.Pending)
            return;
        OrderStatus = OrderStatus.Confirmed;
    }

    /// <summary>
    /// Saga compensation: Stok yetersiz olduğunda sipariş iptal edilir ve ödeme iade edilir.
    /// </summary>
    public void MarkRefundedAndCancelled(string? reason = null)
    {
        if (OrderStatus == OrderStatus.Cancelled)
            return;

        OrderStatus = OrderStatus.Cancelled;
        PaymentStatus = PaymentStatus.Refunded;
        CancellationReason = reason ?? "İptal edildi";
    }
}
