using MediatR;
using ECommerce.Order.Application.Interfaces;
using ECommerce.Order.Application.Queries;

namespace ECommerce.Order.Application.Handlers;

/// <summary>
/// CQRS Query Handler - Sipariş detayı okuma.
/// </summary>
public class GetOrderByIdQueryHandler : IRequestHandler<GetOrderByIdQuery, OrderDetailDto?>
{
    private readonly IOrderReadRepository _readRepository;

    public GetOrderByIdQueryHandler(IOrderReadRepository readRepository)
    {
        _readRepository = readRepository;
    }

    public Task<OrderDetailDto?> Handle(GetOrderByIdQuery request, CancellationToken cancellationToken)
        => _readRepository.GetByIdAsync(request.OrderId, cancellationToken);
}
