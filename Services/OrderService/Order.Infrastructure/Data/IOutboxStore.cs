namespace ECommerce.Order.Infrastructure.Data;

public interface IOutboxStore
{
    /// <summary>FOR UPDATE SKIP LOCKED ile batch claim eder. Concurrent instance'lar aynı satırı almaz.</summary>
    Task<IReadOnlyList<OutboxMessage>> ClaimBatchAsync(int limit, string instanceId, CancellationToken cancellationToken = default);
    Task MarkProcessedAsync(Guid id, CancellationToken cancellationToken = default);
}
