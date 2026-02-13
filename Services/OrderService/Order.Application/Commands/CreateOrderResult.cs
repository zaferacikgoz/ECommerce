using ECommerce.Order.Domain.Enums;

namespace ECommerce.Order.Application.Commands;

/// <summary>
/// Sipariş oluşturma sonucu - stok hatası durumunda Status=Cancelled, Message="Stok hatası" döner.
/// </summary>
public record CreateOrderResult(
    Guid OrderId,
    OrderStatus Status,
    string? Message = null);
