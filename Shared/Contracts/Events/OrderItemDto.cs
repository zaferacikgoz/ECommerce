using System.Text.Json.Serialization;

namespace ECommerce.Shared.Contracts.Events;

/// <summary>
/// Sipariş kalemi - OrderCreatedEvent, OrderStockReservedEvent, OrderStockNotFoundEvent için ortak DTO.
/// </summary>
public record OrderItemDto(Guid ProductId, int Quantity);
