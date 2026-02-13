using Microsoft.AspNetCore.Builder;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace ECommerce.Shared.Observability;

public static class ObservabilityExtensions
{
    /// <summary>
    /// Correlation ID + Global Exception middleware ekler.
    /// </summary>
    public static IApplicationBuilder UseObservability(this IApplicationBuilder app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseMiddleware<GlobalExceptionMiddleware>();
        return app;
    }

    /// <summary>
    /// OpenTelemetry tracing yapılandırması.
    /// </summary>
    public static TracerProviderBuilder AddECommerceTracing(this TracerProviderBuilder builder, string serviceName)
    {
        return builder
            .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService(serviceName))
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation();
    }
}
