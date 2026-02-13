using RabbitMQ.Client;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ECommerce.Shared.Messaging.Abstractions;
using ECommerce.Shared.Observability;
using Microsoft.Extensions.Logging;
using Polly;

namespace ECommerce.Shared.Messaging.RabbitMq;

/// <summary>
/// Topic Exchange kullanan RabbitMQ mesajlaşma katmanı.
/// Exchange: ecommerce.topic | Routing: order.created, order.stock.reserved, order.stock.notfound
/// DLQ: Başarısız mesajlar (retry sonrası nack) ecommerce.dlx -> *.dlq kuyruklarına gider.
/// </summary>
public class RabbitMqMessageBus : IMessageBus, IDisposable
{
    private const string ExchangeName = "ecommerce.topic";
    private const string ExchangeType = "topic";
    private const string DeadLetterExchange = "ecommerce.dlx";
    private const string DeadLetterExchangeType = "direct";

    private static readonly IReadOnlyDictionary<string, (string Queue, string RoutingKey)> EventRouting = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
    {
        ["OrderCreatedEvent"] = ("order.created", "order.created"),
        ["OrderStockReservedEvent"] = ("order.stock.reserved", "order.stock.reserved"),
        ["OrderStockNotFoundEvent"] = ("order.stock.notfound", "order.stock.notfound"),
        ["ReserveStockRequestEvent"] = ("saga.reserve.stock.request", "saga.reserve.stock.request"),
        ["StockReservedEvent"] = ("saga.stock.reserved", "saga.stock.reserved"),
        ["StockReservationFailedEvent"] = ("saga.stock.reservation.failed", "saga.stock.reservation.failed"),
    };

    private readonly IConnection _connection;
    private readonly ILogger<RabbitMqMessageBus>? _logger;
    private readonly ConcurrentBag<IModel> _channels = new();

    public RabbitMqMessageBus(IConnection connection, ILogger<RabbitMqMessageBus>? logger = null)
    {
        _connection = connection;
        _logger = logger;
    }

    private static readonly Policy _publishPolicy = Policy
        .Handle<Exception>()
        .CircuitBreaker(5, TimeSpan.FromSeconds(30),
            onBreak: (ex, _) => { /* static - logger not available */ },
            onReset: () => { },
            onHalfOpen: () => { })
        .Wrap(Policy
            .Handle<Exception>()
            .WaitAndRetry(3, i => TimeSpan.FromSeconds(Math.Pow(2, i))));

    public Task PublishAsync<T>(T message, CancellationToken cancellationToken = default)
    {
        _publishPolicy.Execute(() =>
        {
            var typeName = typeof(T).Name;
            if (!EventRouting.TryGetValue(typeName, out var routing))
            {
                routing = (typeName, typeName);
            }

            using var channel = _connection.CreateModel();
            channel.ExchangeDeclare(ExchangeName, ExchangeType, durable: true, autoDelete: false);
            var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));

            var props = channel.CreateBasicProperties();
            props.Persistent = true;
            props.Headers ??= new Dictionary<string, object>();
            if (CorrelationContext.Current is { } ctx)
                props.Headers["X-Correlation-Id"] = ctx.CorrelationId;
            var activity = Activity.Current;
            if (activity != null)
                props.Headers["traceparent"] = $"00-{activity.TraceId}-{activity.SpanId}-02";

            channel.BasicPublish(ExchangeName, routing.RoutingKey, props, body);
        });

        return Task.CompletedTask;
    }

    public void Subscribe<T>(Func<T, Task> handler)
    {
        var typeName = typeof(T).Name;
        if (!EventRouting.TryGetValue(typeName, out var routing))
        {
            routing = (typeName, typeName);
        }

        var channel = _connection.CreateModel();
        _channels.Add(channel);

        channel.ExchangeDeclare(ExchangeName, ExchangeType, durable: true, autoDelete: false);
        DeclareDeadLetterInfrastructure(channel);

        var queueArgs = new Dictionary<string, object>
        {
            ["x-dead-letter-exchange"] = DeadLetterExchange,
            ["x-dead-letter-routing-key"] = routing.RoutingKey
        };
        channel.QueueDeclare(routing.Queue, durable: true, exclusive: false, autoDelete: false, arguments: queueArgs);
        channel.QueueBind(routing.Queue, ExchangeName, routing.RoutingKey);
        channel.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

        _logger?.LogInformation("RabbitMQ kuyruğu dinleniyor: {Queue} (Exchange: {Exchange}, RoutingKey: {RoutingKey})", routing.Queue, ExchangeName, routing.RoutingKey);

        var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        var consumerRetryPolicy = Policy
            .Handle<Exception>()
            .WaitAndRetryAsync(3, i => TimeSpan.FromSeconds(Math.Pow(2, i)),
                onRetry: (ex, span, attempt, _) =>
                    _logger?.LogWarning(ex, "Kuyruk mesajı işlenirken hata (deneme {Attempt}/3). Bekleniyor: {Delay}ms. Queue: {Queue}", attempt, span.TotalMilliseconds, routing.Queue));

        var consumer = new RabbitMQ.Client.Events.EventingBasicConsumer(channel);
        consumer.Received += async (model, ea) =>
        {
            var correlationId = GetHeaderString(ea.BasicProperties?.Headers, "X-Correlation-Id") ?? Guid.NewGuid().ToString("N");
            var traceparent = GetHeaderString(ea.BasicProperties?.Headers, "traceparent");

            CorrelationContext.Current = new CorrelationContext(correlationId);
            using var activity = CreateActivityFromTraceParent(traceparent, routing.Queue);
            activity?.SetTag("messaging.system", "rabbitmq");
            activity?.SetTag("messaging.destination.name", routing.Queue);

            try
            {
                var body = ea.Body.ToArray();
                var message = JsonSerializer.Deserialize<T>(Encoding.UTF8.GetString(body), jsonOptions);

                if (message == null)
                {
                    _logger?.LogError("Mesaj deserialize edilemedi, DLQ'ya yönlendiriliyor. Queue: {Queue}", routing.Queue);
                    channel.BasicNack(ea.DeliveryTag, false, false);
                    return;
                }

                await consumerRetryPolicy.ExecuteAsync(async () => await handler(message));
                channel.BasicAck(ea.DeliveryTag, false);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Kuyruk mesajı tüm retry denemelerinden sonra başarısız, DLQ'ya yönlendiriliyor. Queue: {Queue}", routing.Queue);
                channel.BasicNack(ea.DeliveryTag, false, false);
            }
            finally
            {
                CorrelationContext.Current = null;
            }
        };

        channel.BasicConsume(routing.Queue, autoAck: false, consumer: consumer);
    }

    /// <summary>
    /// Topic Exchange, DLX, DLQ ve tüm kuyrukları (bindings ile) oluşturur.
    /// </summary>
    public void DeclareQueues(params string[] eventTypeNames)
    {
        using var channel = _connection.CreateModel();

        channel.ExchangeDeclare(ExchangeName, ExchangeType, durable: true, autoDelete: false);
        _logger?.LogInformation("RabbitMQ Topic Exchange oluşturuldu: {Exchange}", ExchangeName);

        DeclareDeadLetterInfrastructure(channel);

        foreach (var typeName in eventTypeNames)
        {
            if (EventRouting.TryGetValue(typeName, out var routing))
            {
                var queueArgs = new Dictionary<string, object>
                {
                    ["x-dead-letter-exchange"] = DeadLetterExchange,
                    ["x-dead-letter-routing-key"] = routing.RoutingKey
                };
                channel.QueueDeclare(routing.Queue, durable: true, exclusive: false, autoDelete: false, arguments: queueArgs);
                channel.QueueBind(routing.Queue, ExchangeName, routing.RoutingKey);
                _logger?.LogInformation("Kuyruk oluşturuldu ve bağlandı: {Queue} -> {Exchange} [{RoutingKey}]", routing.Queue, ExchangeName, routing.RoutingKey);
            }
        }
    }

    /// <summary>
    /// DLX (Dead Letter Exchange) ve her ana kuyruk için DLQ oluşturur.
    /// Nack(requeue:false) edilen mesajlar otomatik olarak ilgili DLQ'ya gider.
    /// Not: Mevcut kuyruklar DLX args olmadan oluşturulduysa, önce silinmeli (RabbitMQ Management / rabbitmqctl).
    /// </summary>
    private static void DeclareDeadLetterInfrastructure(IModel channel)
    {
        channel.ExchangeDeclare(DeadLetterExchange, DeadLetterExchangeType, durable: true, autoDelete: false);

        foreach (var (queueName, routingKey) in EventRouting.Values.Distinct())
        {
            var dlqName = $"{queueName}.dlq";
            channel.QueueDeclare(dlqName, durable: true, exclusive: false, autoDelete: false);
            channel.QueueBind(dlqName, DeadLetterExchange, routingKey);
        }
    }

    private static string? GetHeaderString(IDictionary<string, object>? headers, string key)
    {
        if (headers == null || !headers.TryGetValue(key, out var val)) return null;
        return val is byte[] ba ? Encoding.UTF8.GetString(ba) : val?.ToString();
    }

    private static Activity? CreateActivityFromTraceParent(string? traceparent, string queueName)
    {
        if (string.IsNullOrEmpty(traceparent) || !ActivityContext.TryParse(traceparent, null, out var ctx))
            return null;
        try
        {
            var activity = new Activity("rabbitmq.consume");
            activity.SetParentId(ctx.TraceId, ctx.SpanId, ctx.TraceFlags);
            activity.SetTag("messaging.operation", "receive");
            activity.Start();
            return activity;
        }
        catch { return null; }
    }

    private bool _disposed;

    public void Dispose()
    {
        if (_disposed) return;
        foreach (var channel in _channels)
        {
            try { channel?.Dispose(); } catch { /* ignore */ }
        }
        _channels.Clear();
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
