using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using RabbitMQ.Client;
using ECommerce.Shared.Messaging.Abstractions;
using ECommerce.Notification.Application.Handlers;
using ECommerce.Notification.Application.Interfaces;
using ECommerce.Notification.Infrastructure.Messaging;
using ECommerce.Notification.Infrastructure.Persistence;

namespace ECommerce.Notification.Infrastructure;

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
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<SendOrderNotificationHandler>();
        services.AddScoped<SendStockNotFoundNotificationHandler>();
        services.AddSingleton<OrderStockReservedConsumer>();
        services.AddSingleton<OrderStockNotFoundConsumer>();
        services.AddHostedService<RabbitMqStartupHostedService>();
        services.AddHostedService<OrderStockReservedConsumerHostedService>();
        services.AddHostedService<OrderStockNotFoundConsumerHostedService>();

        return services;
    }
}
