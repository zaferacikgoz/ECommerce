namespace ECommerce.Stock.Infrastructure.Data;

/// <summary>Idempotency için işlenmiş sipariş event'leri. OrderId benzersiz.</summary>
public class ProcessedOrderEvent
{
    public Guid OrderId { get; set; }
    public DateTime ProcessedAt { get; set; }
}
