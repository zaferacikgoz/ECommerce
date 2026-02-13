using ECommerce.Order.Application.Exceptions;
using ECommerce.Shared.Observability;
using FluentValidation;

namespace ECommerce.Order.API;

/// <summary>
/// Order.API özel exception → HTTP response mapping.
/// </summary>
public class OrderExceptionMapper : IExceptionResponseMapper
{
    public (int StatusCode, object Body)? Map(Exception exception)
    {
        if (exception is ValidationException validationException)
        {
            return (StatusCodes.Status400BadRequest, new
            {
                errors = validationException.Errors.Select(e => new { e.PropertyName, e.ErrorMessage }),
                code = "ValidationError"
            });
        }

        if (exception is IdempotencyConflictException idempotencyException)
        {
            return (StatusCodes.Status409Conflict, new
            {
                error = idempotencyException.Message,
                code = "IdempotencyKeyConflict"
            });
        }

        return null;
    }
}
