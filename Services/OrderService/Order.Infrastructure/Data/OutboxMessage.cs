namespace ECommerce.Order.Infrastructure.Data;

public class OutboxMessage
{
    public Guid Id { get; set; }
    public string EventType { get; set; } = null!;
    public string Payload { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
    /// <summary>Concurrent processing: claim süresi dolana kadar diğer instance'lar işlemez.</summary>
    public DateTime? LockedUntil { get; set; }
    public string? LockedBy { get; set; }
}
