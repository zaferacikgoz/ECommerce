using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace ECommerce.Shared.Observability;

/// <summary>
/// Global exception handler: Yakalanmayan hataları yakalar, tutarlı JSON döner,
/// CorrelationId ve TraceId ekler.
/// </summary>
public class GlobalExceptionMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private readonly RequestDelegate _next;
    private readonly IHostEnvironment _env;
    private readonly IServiceProvider _services;

    public GlobalExceptionMiddleware(RequestDelegate next, IHostEnvironment env, IServiceProvider services)
    {
        _next = next;
        _env = env;
        _services = services;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        context.Response.ContentType = "application/json";

        var correlationId = CorrelationContext.Current?.CorrelationId;
        var traceId = Activity.Current?.TraceId.ToString();
        var spanId = Activity.Current?.SpanId.ToString();

        var (statusCode, body) = GetResponse(exception);

        context.Response.StatusCode = statusCode;
        if (correlationId != null)
            context.Response.Headers["X-Correlation-Id"] = correlationId;

        var response = new Dictionary<string, object?>();
        if (body != null)
        {
            foreach (var prop in JsonSerializer.SerializeToElement(body).EnumerateObject())
                response[prop.Name] = prop.Value;
        }
        response["correlationId"] = correlationId;
        response["traceId"] = traceId;
        if (spanId != null) response["spanId"] = spanId;

        await context.Response.WriteAsJsonAsync(response, JsonOptions);
    }

    private (int StatusCode, object Body) GetResponse(Exception exception)
    {
        var mapper = _services.GetService<IExceptionResponseMapper>();
        var mapped = mapper?.Map(exception);

        if (mapped.HasValue)
            return mapped.Value;

        return (
            StatusCodes.Status500InternalServerError,
            new
            {
                error = _env.IsDevelopment() ? exception.Message : "Beklenmeyen bir hata oluştu.",
                code = "InternalServerError"
            });
    }
}
