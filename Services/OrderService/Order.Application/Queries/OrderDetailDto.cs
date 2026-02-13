using ECommerce.Order.Domain.Enums;

namespace ECommerce.Order.Application.Queries;

/// <summary>
/// CQRS Read model - Sipariş detayı sorgu sonucu.
/// </summary>
public record OrderDetailDto(
    Guid Id,
    string Email,
    string? PhoneNumber,
    DateTime CreatedAt,
    OrderStatus OrderStatus,
    PaymentStatus PaymentStatus,
    string? CancellationReason,
    IReadOnlyList<OrderItemDetailDto> Items);

/// <summary>
/// CQRS Read model - Sipariş kalemi detayı.
/// </summary>
public record OrderItemDetailDto(Guid ProductId, int Quantity);
