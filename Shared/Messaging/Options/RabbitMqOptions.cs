namespace Shared.Messaging.Options;

public class RabbitMqOptions
{
    public string Host { get; set; } = "rabbitmq";
    public string Exchange { get; set; } = "order.exchange";
}
