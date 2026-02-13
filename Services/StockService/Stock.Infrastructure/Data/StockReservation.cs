namespace ECommerce.Stock.Infrastructure.Data;

/// <summary>
/// Saga compensation: Rezerve edilen stok kaydı. Release ile geri konulacak.
/// </summary>
public class StockReservation
{
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
}
