namespace ECommerce.Order.Infrastructure.Data;

/// <summary>
/// Dağıtık workflow: Sipariş saga durumunun kalıcı kaydı.
/// OrderId ile tek saga instance.
/// </summary>
public class OrderSagaState
{
    public Guid OrderId { get; set; }
    public string Step { get; set; } = null!; // AwaitingStockReservation, Completed
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int RetryCount { get; set; }
}
