using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using RabbitMQ.Client;
using ECommerce.Shared.Messaging.Abstractions;
using ECommerce.Stock.Application.Interfaces;
using ECommerce.Stock.Infrastructure.Data;
using ECommerce.Stock.Infrastructure.Messaging;
using ECommerce.Stock.Infrastructure.Persistence;
using ECommerce.Stock.Infrastructure.Services;

namespace Stock.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var rabbitHost = configuration["RabbitMq:Host"] ?? "localhost";

        services.AddSingleton<IConnection>(sp =>
        {
            var retryPolicy = Policy
                .Handle<Exception>()
                .WaitAndRetry(10, i => TimeSpan.FromSeconds(i * 2));

            return retryPolicy.Execute(() =>
            {
                var factory = new ConnectionFactory { HostName = rabbitHost };
                return factory.CreateConnection();
            });
        });

        services.AddSingleton<IMessageBus>(sp => new ECommerce.Shared.Messaging.RabbitMq.RabbitMqMessageBus(
            sp.GetRequiredService<IConnection>(),
            sp.GetService<Microsoft.Extensions.Logging.ILogger<ECommerce.Shared.Messaging.RabbitMq.RabbitMqMessageBus>>()));
        services.AddSingleton<IStockRepository, StockRepository>();
        services.AddSingleton<IOrderStockProcessor>(sp =>
        {
            var factory = sp.GetRequiredService<IDbContextFactory<StockDbContext>>();
            var logger = sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<OrderStockProcessor>>();
            var defaultQty = configuration.GetValue("Stock:DefaultQuantity", 100);
            return new OrderStockProcessor(factory, logger, defaultQty);
        });
        services.AddSingleton<IStockReleaseProcessor, StockReleaseProcessor>();
        services.AddSingleton<ReserveStockRequestConsumer>();
        services.AddHostedService<RabbitMqStartupHostedService>();
        services.AddHostedService<ReserveStockRequestConsumerHostedService>();

        return services;
    }
}
