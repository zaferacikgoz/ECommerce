using System.Text.Json.Serialization;

namespace ECommerce.Shared.Contracts.Events;

public class OrderStockNotFoundEvent
{
    public Guid OrderId { get; }
    public string Email { get; }
    public string? PhoneNumber { get; }
    /// <summary>Stok yetersiz olan veya bulunamayan ürünler.</summary>
    public IReadOnlyList<OrderItemDto> FailedItems { get; }

    [JsonConstructor]
    public OrderStockNotFoundEvent(Guid orderId, string email, IReadOnlyList<OrderItemDto> failedItems, string? phoneNumber = null)
    {
        OrderId = orderId;
        Email = email;
        PhoneNumber = phoneNumber;
        FailedItems = failedItems ?? [];
    }
}
