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
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}"));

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
builder.Services.AddScoped<IIdempotencyStore, IdempotencyStore>();
builder.Services.AddScoped<IOutboxStore, OutboxStore>();
builder.Services.AddHostedService<OutboxPublisherHostedService>();

// Health checks
builder.Services.AddHealthChecks()
    .AddNpgSql(
        builder.Configuration.GetConnectionString("DefaultConnection")!,
        name: "postgres",
        tags: ["db", "ready"])
    .AddRabbitMQ();

// Stock API'den ProductId doğrulama (Retry + Circuit Breaker)
builder.Services.AddHttpClient<IProductService, StockProductService>((sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<StockApiOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/'));
})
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

var app = builder.Build();

// EF migrations ile schema güncelleme
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
    await db.Database.MigrateAsync();
}

// RabbitMQ kuyruklarını oluştur (Order ilk başlayan olabilir)
using (var scope = app.Services.CreateScope())
{
    var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
    bus.DeclareQueues(
        typeof(OrderCreatedEvent).Name,
        typeof(OrderStockReservedEvent).Name,
        typeof(OrderStockNotFoundEvent).Name);
}

app.UseSerilogRequestLogging();
app.UseSwagger();
app.UseSwaggerUI();

app.UseExceptionHandler(appError =>
{
    appError.Run(async context =>
    {
        context.Response.ContentType = "application/json";
        var exception = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;

        if (exception is ValidationException validationException)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            var errors = validationException.Errors.Select(e => new { e.PropertyName, e.ErrorMessage });
            await context.Response.WriteAsJsonAsync(new { errors });
            return;
        }

        if (exception is IdempotencyConflictException idempotencyException)
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(new
            {
                error = idempotencyException.Message,
                code = "IdempotencyKeyConflict"
            });
            return;
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new { error = exception?.Message ?? "Beklenmeyen bir hata oluştu." });
    });
});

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
