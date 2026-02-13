using RabbitMQ.Client;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using ECommerce.Shared.Messaging.Abstractions;
using Microsoft.Extensions.Logging;
using Polly;

namespace ECommerce.Shared.Messaging.RabbitMq;

/// <summary>
/// Topic Exchange kullanan RabbitMQ mesajlaşma katmanı.
/// Exchange: ecommerce.topic | Routing: order.created, order.stock.reserved, order.stock.notfound
/// </summary>
public class RabbitMqMessageBus : IMessageBus, IDisposable
{
    private const string ExchangeName = "ecommerce.topic";
    private const string ExchangeType = "topic";

    private static readonly IReadOnlyDictionary<string, (string Queue, string RoutingKey)> EventRouting = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
    {
        ["OrderCreatedEvent"] = ("order.created", "order.created"),
        ["OrderStockReservedEvent"] = ("order.stock.reserved", "order.stock.reserved"),
        ["OrderStockNotFoundEvent"] = ("order.stock.notfound", "order.stock.notfound"),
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
            channel.BasicPublish(ExchangeName, routing.RoutingKey, body: body);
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
        channel.QueueDeclare(routing.Queue, durable: true, exclusive: false, autoDelete: false);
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
            try
            {
                var body = ea.Body.ToArray();
                var message = JsonSerializer.Deserialize<T>(Encoding.UTF8.GetString(body), jsonOptions);

                if (message == null)
                {
                    _logger?.LogError("Mesaj deserialize edilemedi, atılıyor (requeue yok). Queue: {Queue}", routing.Queue);
                    channel.BasicNack(ea.DeliveryTag, false, false);
                    return;
                }

                await consumerRetryPolicy.ExecuteAsync(async () => await handler(message));
                channel.BasicAck(ea.DeliveryTag, false);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Kuyruk mesajı tüm retry denemelerinden sonra başarısız. Queue: {Queue}", routing.Queue);
                channel.BasicNack(ea.DeliveryTag, false, false);
            }
        };

        channel.BasicConsume(routing.Queue, autoAck: false, consumer: consumer);
    }

    /// <summary>
    /// Topic Exchange ve tüm kuyrukları (bindings ile) oluşturur.
    /// </summary>
    public void DeclareQueues(params string[] eventTypeNames)
    {
        using var channel = _connection.CreateModel();

        channel.ExchangeDeclare(ExchangeName, ExchangeType, durable: true, autoDelete: false);
        _logger?.LogInformation("RabbitMQ Topic Exchange oluşturuldu: {Exchange}", ExchangeName);

        foreach (var typeName in eventTypeNames)
        {
            if (EventRouting.TryGetValue(typeName, out var routing))
            {
                channel.QueueDeclare(routing.Queue, durable: true, exclusive: false, autoDelete: false);
                channel.QueueBind(routing.Queue, ExchangeName, routing.RoutingKey);
                _logger?.LogInformation("Kuyruk oluşturuldu ve bağlandı: {Queue} -> {Exchange} [{RoutingKey}]", routing.Queue, ExchangeName, routing.RoutingKey);
            }
        }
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
