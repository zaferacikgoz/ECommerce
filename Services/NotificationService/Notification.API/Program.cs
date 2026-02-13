using Microsoft.EntityFrameworkCore;
using Serilog;
using ECommerce.Notification.Application.Interfaces;
using ECommerce.Notification.Infrastructure;
using ECommerce.Notification.Infrastructure.Data;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((context, _, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "Notification.API")
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}"));

// Services
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// PostgreSQL DbContext (Repository DbContext kullanıyor - Scoped)
builder.Services.AddDbContext<NotificationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// Infrastructure (RabbitMQ, consumers)
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// Ensure database is created
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Notification.Startup");
    try
    {
        await db.Database.EnsureCreatedAsync();
        logger.LogInformation("Notification veritabanı hazır (EnsureCreated). Connection: {Connection}",
            builder.Configuration.GetConnectionString("DefaultConnection")?.Replace("Password=postgres", "Password=***"));
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Notification veritabanı oluşturulamadı");
        throw;
    }
}

// Configure the HTTP request pipeline.
app.UseSerilogRequestLogging();
app.UseSwagger();
app.UseSwaggerUI();

app.MapControllers();

// Bildirimleri listelemek için endpoint (kontrol amaçlı)
app.MapGet("/api/notifications", async (INotificationRepository repo) =>
{
    var list = await repo.GetAllAsync();
    return Results.Ok(list.Select(n => new
    {
        n.Id,
        n.OrderId,
        n.Channel,
        Recipient = n.Recipient,
        n.Message,
        n.IsSent,
        n.CreatedAt
    }));
}).WithTags("Notifications");

try
{
    Log.Information("Notification.API başlatılıyor");
    app.Run();
}
finally
{
    Log.CloseAndFlush();
}
