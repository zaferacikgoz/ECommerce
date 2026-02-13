using System.Text.Json.Serialization;

namespace ECommerce.Shared.Contracts.Events;

/// <summary>
/// Order → Stock: Stok rezervasyonu talebi (dağıtık saga step 1).
/// </summary>
public class ReserveStockRequestEvent
{
    public Guid OrderId { get; }
    public string Email { get; }
    public string? PhoneNumber { get; }
    public IReadOnlyList<OrderItemDto> Items { get; }

    [JsonConstructor]
    public ReserveStockRequestEvent(Guid orderId, string email, IReadOnlyList<OrderItemDto> items, string? phoneNumber = null)
    {
        OrderId = orderId;
        Email = email;
        PhoneNumber = phoneNumber;
        Items = items ?? [];
    }
}
