namespace ECommerce.Order.Infrastructure.Data;

/// <summary>
/// Idempotency-Key ile sipariş eşlemesi. Aynı key ile tekrarlanan isteklerde mevcut OrderId döner.
/// </summary>
public class IdempotencyRecord
{
    public Guid Id { get; set; }
    public string IdempotencyKey { get; set; } = null!;
    public Guid OrderId { get; set; }
    public DateTime CreatedAt { get; set; }
}
