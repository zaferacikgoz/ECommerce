using ECommerce.Order.API;
using ECommerce.Shared.Observability;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using ECommerce.Order.Application.Behaviors;
using ECommerce.Order.Application.Exceptions;
using ECommerce.Order.Application.Validators;
using ECommerce.Shared.Contracts.Events;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Polly;
using Microsoft.Extensions.Http.Resilience;
using RabbitMQ.Client;
using Serilog;
using ECommerce.Order.API.Options;
using ECommerce.Order.Application.Commands;
using ECommerce.Order.Application.Interfaces;
using ECommerce.Order.Infrastructure.Data;
using ECommerce.Order.Infrastructure.Messaging;
using ECommerce.Order.Infrastructure.Services;
using ECommerce.Shared.Messaging.Abstractions;
using ECommerce.Shared.Messaging.RabbitMq;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, _, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "Order.API")
    .Enrich.With<SerilogTraceEnricher>()
    .WriteTo.Console(new Serilog.Formatting.Compact.CompactJsonFormatter()));

builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection(RabbitMqOptions.SectionName));
builder.Services.Configure<StockApiOptions>(builder.Configuration.GetSection(StockApiOptions.SectionName));

// Controllers
builder.Services.AddControllers();

// Swagger / OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// PostgreSQL DbContext
builder.Services.AddDbContext<OrderDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// RabbitMQ (Polly retry - RabbitMQ hazır olana kadar bekler)
builder.Services.AddSingleton<IConnection>(sp =>
{
    var options = sp.GetRequiredService<IOptions<RabbitMqOptions>>().Value;
    var rabbitHost = options.Host;
    var retryPolicy = Policy
        .Handle<Exception>()
        .WaitAndRetry(10, i => TimeSpan.FromSeconds(i * 2));

    return retryPolicy.Execute(() =>
    {
        var factory = new ConnectionFactory { HostName = rabbitHost };
        return factory.CreateConnection();
    });
});
builder.Services.AddSingleton<IMessageBus, RabbitMqMessageBus>();

// MediatR
builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssembly(typeof(CreateOrderCommand).Assembly));

// FluentValidation
builder.Services.AddValidatorsFromAssembly(typeof(CreateOrderCommand).Assembly);
builder.Services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IOrderReadRepository, OrderReadRepository>();
builder.Services.AddScoped<IIdempotencyStore, IdempotencyStore>();
builder.Services.AddScoped<IOutboxStore, OutboxStore>();
builder.Services.AddSingleton<StockReservedConsumer>();
builder.Services.AddSingleton<StockReservationFailedConsumer>();
builder.Services.AddHostedService<OutboxPublisherHostedService>();
builder.Services.AddHostedService<StockReservedConsumerHostedService>();
builder.Services.AddHostedService<StockReservationFailedConsumerHostedService>();
builder.Services.AddHostedService<SagaRecoveryHostedService>();

// Health checks
builder.Services.AddHealthChecks()
    .AddNpgSql(
        builder.Configuration.GetConnectionString("DefaultConnection")!,
        name: "postgres",
        tags: ["db", "ready"])
    .AddRabbitMQ();

// OpenTelemetry distributed tracing
builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r.AddService("Order.API"))
    .WithTracing(t => t
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddSource("ECommerce")
        .AddConsoleExporter());

// Global exception handling - Order.API özel mapper
builder.Services.AddSingleton<IExceptionResponseMapper, OrderExceptionMapper>();

// Trace propagation için HttpClient handler (Correlation ID + traceparent)
builder.Services.AddTransient<TracePropagationHandler>();

// Stock API'den ProductId doğrulama (Retry + Circuit Breaker) + Trace propagation
builder.Services.AddHttpClient<IProductService, StockProductService>((sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<StockApiOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/'));
})
.AddHttpMessageHandler<TracePropagationHandler>()
.AddStandardResilienceHandler(options =>
{
    options.Retry.MaxRetryAttempts = 3;
    options.Retry.BackoffType = Polly.DelayBackoffType.Exponential;
    options.Retry.UseJitter = true;
    options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
    options.CircuitBreaker.FailureRatio = 0.5;
    options.CircuitBreaker.MinimumThroughput = 5;
    options.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(30);
});

// Saga orchestration: Stock rezervasyonu (sync HTTP, timeout + retry)
builder.Services.AddHttpClient<IStockReserveService, StockReserveService>((sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<StockApiOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/'));
    client.Timeout = TimeSpan.FromSeconds(30);
})
.AddHttpMessageHandler<TracePropagationHandler>()
.AddStandardResilienceHandler(options =>
{
    options.Retry.MaxRetryAttempts = 3;
    options.Retry.BackoffType = Polly.DelayBackoffType.Exponential;
    options.Retry.UseJitter = true;
    options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
    options.CircuitBreaker.FailureRatio = 0.5;
    options.CircuitBreaker.MinimumThroughput = 5;
    options.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(30);
});

// Saga compensation: Stok geri koyma (CancelOrder için)
builder.Services.AddHttpClient<IStockReleaseService, StockReleaseService>((sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<StockApiOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/'));
    client.Timeout = TimeSpan.FromSeconds(15);
})
.AddHttpMessageHandler<TracePropagationHandler>();

var app = builder.Build();

// EF migrations ile schema güncelleme
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
    await db.Database.MigrateAsync();
}

// RabbitMQ kuyruklarını oluştur (dağıtık saga dahil)
using (var scope = app.Services.CreateScope())
{
    var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
    bus.DeclareQueues(
        typeof(OrderStockReservedEvent).Name,
        typeof(OrderStockNotFoundEvent).Name,
        typeof(ReserveStockRequestEvent).Name,
        typeof(StockReservedEvent).Name,
        typeof(StockReservationFailedEvent).Name);
}

app.UseObservability();
app.UseSerilogRequestLogging();
app.UseSwagger();
app.UseSwaggerUI();

app.MapControllers();
app.MapHealthChecks("/health");

try
{
    Log.Information("Order.API başlatılıyor");
    app.Run();
}
finally
{
    Log.CloseAndFlush();
}
