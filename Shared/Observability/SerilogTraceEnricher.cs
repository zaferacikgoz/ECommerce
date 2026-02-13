using Serilog.Core;
using Serilog.Events;
using System.Diagnostics;

namespace ECommerce.Shared.Observability;

/// <summary>
/// Serilog enricher: TraceId, SpanId, CorrelationId her log event'e eklenir.
/// </summary>
public class SerilogTraceEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        var activity = Activity.Current;
        if (activity != null)
        {
            logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty("TraceId", activity.TraceId.ToString()));
            logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty("SpanId", activity.SpanId.ToString()));
        }

        if (CorrelationContext.Current is { } ctx)
            logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty("CorrelationId", ctx.CorrelationId));
    }
}
