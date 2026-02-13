namespace ECommerce.Order.Application.Commands;

public record CreateOrderItemDto(Guid ProductId, int Quantity);
