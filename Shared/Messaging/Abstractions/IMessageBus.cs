namespace ECommerce.Shared.Messaging.Abstractions;

public interface IMessageBus
{
    Task PublishAsync<T>(T message, CancellationToken cancellationToken = default);
    void Subscribe<T>(Func<T, Task> handler);
    void DeclareQueues(params string[] queueNames);
}
