using MediatR;

namespace ECommerce.Order.Application.Commands;

public record CreateOrderCommand(IReadOnlyList<CreateOrderItemDto> Items, string Email, string? PhoneNumber = null, string? IdempotencyKey = null)
    : IRequest<CreateOrderResult>;
