using System.Text.Json.Serialization;

namespace ECommerce.Shared.Contracts.Events;

public class OrderStockReservedEvent
{
    public Guid OrderId { get; }
    public string Email { get; }
    public string? PhoneNumber { get; }
    public IReadOnlyList<OrderItemDto> Items { get; }

    [JsonConstructor]
    public OrderStockReservedEvent(Guid orderId, string email, IReadOnlyList<OrderItemDto> items, string? phoneNumber = null)
    {
        OrderId = orderId;
        Email = email;
        PhoneNumber = phoneNumber;
        Items = items ?? [];
    }
}
