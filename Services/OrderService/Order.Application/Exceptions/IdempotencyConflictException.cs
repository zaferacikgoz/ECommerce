namespace ECommerce.Order.Application.Exceptions;

/// <summary>
/// Aynı Idempotency-Key ile eşzamanlı sipariş oluşturma denemesi (race condition).
/// </summary>
public class IdempotencyConflictException : Exception
{
    public IdempotencyConflictException(string idempotencyKey)
        : base($"Idempotency key zaten kullanıldı: {idempotencyKey}") { }
}
