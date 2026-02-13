using System.Diagnostics;

namespace ECommerce.Shared.Observability;

/// <summary>
/// HttpClient için: X-Correlation-Id ve W3C traceparent header'larını outgoing request'e ekler.
/// </summary>
public class TracePropagationHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (CorrelationContext.Current is { } ctx)
            request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, ctx.CorrelationId);

        // W3C Trace Context - OpenTelemetry otomatik ekler ama emin olmak için manuel de ekleyebiliriz
        // Activity.Current propagasyonu genelde AddHttpClientInstrumentation ile yapılır
        var activity = Activity.Current;
        if (activity != null)
        {
            var traceparent = $"00-{activity.TraceId}-{activity.SpanId}-{(activity.ActivityTraceFlags == ActivityTraceFlags.Recorded ? "01" : "00")}";
            request.Headers.TryAddWithoutValidation("traceparent", traceparent);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
