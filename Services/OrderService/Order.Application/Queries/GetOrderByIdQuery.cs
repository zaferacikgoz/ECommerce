using MediatR;

namespace ECommerce.Order.Application.Queries;

/// <summary>
/// CQRS Query - Sipariş detayı sorgusu.
/// </summary>
public record GetOrderByIdQuery(Guid OrderId) : IRequest<OrderDetailDto?>;
