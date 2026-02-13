namespace ECommerce.Order.Application.Interfaces;

/// <summary>
/// Idempotency-Key ile sipariş eşlemesi. Tekrarlanan isteklerde mevcut OrderId döner.
/// </summary>
public interface IIdempotencyStore
{
    /// <summary>Daha önce bu key ile sipariş oluşturulduysa OrderId döner, yoksa null.</summary>
    Task<Guid?> TryGetExistingOrderIdAsync(string idempotencyKey, CancellationToken cancellationToken = default);
}
