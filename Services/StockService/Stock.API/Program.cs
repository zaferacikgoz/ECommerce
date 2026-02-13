using ECommerce.Shared.Contracts.Events;
using ECommerce.Shared.Observability;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using ECommerce.Stock.Application.Interfaces;
using Stock.Infrastructure;
using ECommerce.Stock.Infrastructure.Data;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((context, _, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "Stock.API")
    .Enrich.With<SerilogTraceEnricher>()
    .WriteTo.Console(new Serilog.Formatting.Compact.CompactJsonFormatter()));

// Services
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// PostgreSQL DbContext (sadece Factory - singleton consumer'lar için)
builder.Services.AddDbContextFactory<StockDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// Infrastructure (RabbitMQ, repositories, consumers)
builder.Services.AddInfrastructure(builder.Configuration);

// OpenTelemetry distributed tracing
builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r.AddService("Stock.API"))
    .WithTracing(t => t
        .AddAspNetCoreInstrumentation()
        .AddSource("ECommerce")
        .AddConsoleExporter());

// Health checks
builder.Services.AddHealthChecks()
    .AddNpgSql(
        builder.Configuration.GetConnectionString("DefaultConnection")!,
        name: "postgres",
        tags: ["db", "ready"])
    .AddRabbitMQ(tags: ["messaging", "ready"]);

var app = builder.Build();

// Ensure database is created, ProcessedOrderEvents table and seed initial stock
var stockFactory = app.Services.GetRequiredService<IDbContextFactory<StockDbContext>>();
await using (var db = await stockFactory.CreateDbContextAsync())
{
    await db.Database.EnsureCreatedAsync();
    // Idempotency tablosu (mevcut DB'lere uyum için)
        await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS "ProcessedOrderEvents" (
            "OrderId" uuid NOT NULL PRIMARY KEY,
            "ProcessedAt" timestamp with time zone NOT NULL
        )
        """);
        await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS "StockReservations" (
            "OrderId" uuid NOT NULL,
            "ProductId" uuid NOT NULL,
            "Quantity" integer NOT NULL,
            PRIMARY KEY ("OrderId", "ProductId")
        )
        """);

    if (!await db.StockItems.AnyAsync())
    {
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();
        db.StockItems.Add(new ECommerce.Stock.Domain.Entities.StockItem(p1, "SKU-001", 10));
        db.StockItems.Add(new ECommerce.Stock.Domain.Entities.StockItem(p2, "SKU-002", 100));
        await db.SaveChangesAsync();
    }
}

// Configure the HTTP request pipeline.
app.UseObservability();
app.UseSerilogRequestLogging();
app.UseSwagger();
app.UseSwaggerUI();

app.MapControllers();
app.MapHealthChecks("/health");

// Ürün listesi (stok bilgisiyle)
app.MapGet("/api/products", async (IStockRepository repo) =>
{
    var items = await repo.GetAllAsync();
    return Results.Ok(items.Select(s => new
    {
        s.ProductId,
        s.Sku,
        s.Quantity
    }));
}).WithTags("Products");

// ProductId batch validation - sadece istenen ID'lerin geçerliliğini kontrol eder (tüm ürünleri çekmez)
app.MapPost("/api/products/validate", async (ValidateProductIdsRequest req, IStockRepository repo) =>
{
    if (req.ProductIds == null || req.ProductIds.Count == 0)
        return Results.Ok(new ValidateProductIdsResponse([]));

    var existing = await repo.GetProductIdsExistsAsync(req.ProductIds);
    var invalidIds = req.ProductIds.Where(id => !existing.Contains(id)).ToList();
    return Results.Ok(new ValidateProductIdsResponse(invalidIds));
}).WithTags("Products");

// Saga Orchestration: Order API'den stok rezervasyonu (sync)
app.MapPost("/api/stock/reserve", async (ReserveStockRequest req, IOrderStockProcessor processor) =>
{
    if (req.Items == null || req.Items.Count == 0)
        return Results.Ok(new ReserveStockResponse(true, null));

    var evt = new OrderCreatedEvent(
        req.OrderId, req.Email, req.Items, req.PhoneNumber);

    var (success, failedItems) = await processor.ProcessAsync(evt);
    return Results.Ok(new ReserveStockResponse(success, failedItems));
}).WithTags("Stock");

// Saga compensation: Stok geri koyma
app.MapPost("/api/stock/release", async (ReleaseStockRequest req, IStockReleaseProcessor processor) =>
{
    if (req.Items == null || req.Items.Count == 0)
        return Results.Ok();

    await processor.ReleaseAsync(req.OrderId, req.Items);
    return Results.Ok();
}).WithTags("Stock");

// Ürün ekleme (tabloya kayıt)
app.MapPost("/api/products", async (AddProductRequest req, IStockRepository repo) =>
{
    if (string.IsNullOrWhiteSpace(req.Sku) || req.Quantity < 0)
        return Results.BadRequest("Sku zorunludur ve Quantity 0 veya pozitif olmalıdır.");

    var productId = Guid.NewGuid();
    var item = new ECommerce.Stock.Domain.Entities.StockItem(productId, req.Sku.Trim(), req.Quantity);
    await repo.AddAsync(item);
    return Results.Created($"/api/products", new { productId = item.ProductId, item.Sku, item.Quantity });
}).WithTags("Products");

try
{
    Log.Information("Stock.API başlatılıyor");
    app.Run();
}
finally
{
    Log.CloseAndFlush();
}

record AddProductRequest(string Sku, int Quantity);
record ValidateProductIdsRequest(List<Guid> ProductIds);
record ValidateProductIdsResponse(List<Guid> InvalidIds);
record ReserveStockRequest(Guid OrderId, string Email, List<OrderItemDto> Items, string? PhoneNumber);
record ReserveStockResponse(bool Success, List<OrderItemDto>? FailedItems);
record ReleaseStockRequest(Guid OrderId, List<OrderItemDto> Items);
