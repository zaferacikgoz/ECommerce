using System.Diagnostics;

namespace ECommerce.Shared.Observability;

/// <summary>
/// Correlation ID middleware: Request'ten X-Correlation-Id okur veya yeni üretir,
/// response header'a ekler, ExecutionContext'e yerleştirir.
/// </summary>
public class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-Id";
    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers[HeaderName].FirstOrDefault()
            ?? Guid.NewGuid().ToString("N");

        context.Response.Headers[HeaderName] = correlationId;
        context.Items[HeaderName] = correlationId;

        CorrelationContext.Current = new CorrelationContext(correlationId);
        Activity.Current?.SetTag("correlation.id", correlationId);

        try
        {
            await _next(context);
        }
        finally
        {
            CorrelationContext.Current = null;
        }
    }
}

/// <summary>
/// AsyncLocal ile request scope'unda Correlation ID taşır (RabbitMQ consumer dahil).
/// </summary>
public sealed class CorrelationContext
{
    private static readonly AsyncLocal<CorrelationContext?> _current = new();

    public static CorrelationContext? Current
    {
        get => _current.Value;
        set => _current.Value = value;
    }

    public string CorrelationId { get; }

    public CorrelationContext(string correlationId) => CorrelationId = correlationId;
}
