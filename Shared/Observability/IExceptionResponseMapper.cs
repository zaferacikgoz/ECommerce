namespace ECommerce.Shared.Observability;

/// <summary>
/// API'ye özel exception → HTTP response mapping.
/// Kayıtlı değilse veya null dönerse varsayılan 500 döner.
/// </summary>
public interface IExceptionResponseMapper
{
    /// <summary>
    /// Exception için özel HTTP status + body. Null = varsayılan 500 kullan.
    /// </summary>
    (int StatusCode, object Body)? Map(Exception exception);
}
