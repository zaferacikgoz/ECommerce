using System.Text.Json.Serialization;

namespace ECommerce.Shared.Contracts.Events;

/// <summary>
/// Stock → Order: Stok rezervasyonu başarısız (dağıtık saga compensation).
/// </summary>
public class StockReservationFailedEvent
{
    public Guid OrderId { get; }
    public string Email { get; }
    public string? PhoneNumber { get; }
    public IReadOnlyList<OrderItemDto> FailedItems { get; }

    [JsonConstructor]
    public StockReservationFailedEvent(Guid orderId, string email, IReadOnlyList<OrderItemDto> failedItems, string? phoneNumber = null)
    {
        OrderId = orderId;
        Email = email;
        PhoneNumber = phoneNumber;
        FailedItems = failedItems ?? [];
    }
}
