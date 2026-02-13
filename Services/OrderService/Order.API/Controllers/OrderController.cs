using MediatR;
using Microsoft.AspNetCore.Mvc;
using ECommerce.Order.Application.Commands;

namespace ECommerce.Order.API.Controllers;

[ApiController]
[Route("api/v1/orders")]
public class OrdersController : ControllerBase
{
    private readonly IMediator _mediator;

    public OrdersController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost]
    [ProducesResponseType(typeof(CreateOrderResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(object))]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Create(CreateOrderCommand cmd, CancellationToken cancellationToken = default)
    {
        var idempotencyKey = Request.Headers["Idempotency-Key"].FirstOrDefault();
        var command = string.IsNullOrEmpty(idempotencyKey) ? cmd : cmd with { IdempotencyKey = idempotencyKey };

        var id = await _mediator.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, new CreateOrderResponse(id));
    }

    [HttpGet("{id:guid}", Name = nameof(GetById))]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        // GET endpoint - Location header için route tanımı; tam implementasyon için GetOrderQuery eklenebilir
        return NotFound();
    }
}

public record CreateOrderResponse(Guid OrderId);
public record OrderResponse(Guid Id, string Email, string? PhoneNumber, DateTime CreatedAt);
