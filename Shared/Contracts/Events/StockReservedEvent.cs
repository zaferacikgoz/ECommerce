using System.Text.Json.Serialization;

namespace ECommerce.Shared.Contracts.Events;

/// <summary>
/// Stock → Order: Stok başarıyla rezerve edildi (dağıtık saga response).
/// </summary>
public class StockReservedEvent
{
    public Guid OrderId { get; }
    public string Email { get; }
    public string? PhoneNumber { get; }
    public IReadOnlyList<OrderItemDto> Items { get; }

    [JsonConstructor]
    public StockReservedEvent(Guid orderId, string email, IReadOnlyList<OrderItemDto> items, string? phoneNumber = null)
    {
        OrderId = orderId;
        Email = email;
        PhoneNumber = phoneNumber;
        Items = items ?? [];
    }
}
