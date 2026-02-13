namespace ECommerce.Order.Domain.Enums;

/// <summary>
/// Saga adımları - geçiş validasyonu için.
/// AwaitingStockReservation → Completed (success) veya Completed (cancelled)
/// </summary>
public static class OrderSagaStep
{
    public const string AwaitingStockReservation = "AwaitingStockReservation";
    public const string Completed = "Completed";

    public static bool CanTransitionTo(string from, string to)
    {
        if (to == Completed)
            return from == AwaitingStockReservation;
        return false;
    }
}
