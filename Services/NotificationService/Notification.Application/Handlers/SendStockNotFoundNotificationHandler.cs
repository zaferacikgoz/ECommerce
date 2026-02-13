using Microsoft.Extensions.Logging;
using ECommerce.Shared.Contracts.Events;
using ECommerce.Notification.Application.Interfaces;
using ECommerce.Notification.Domain.Enums;
using NotificationEntity = ECommerce.Notification.Domain.Entities.Notification;

namespace ECommerce.Notification.Application.Handlers;

public class SendStockNotFoundNotificationHandler
{
    private readonly INotificationRepository _repository;
    private readonly ILogger<SendStockNotFoundNotificationHandler> _logger;

    public SendStockNotFoundNotificationHandler(
        INotificationRepository repository,
        ILogger<SendStockNotFoundNotificationHandler> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    /// <summary>
    /// Stok bulunamadığında iç bildirim oluşturur. Email ve SMS ile bildirilir.
    /// </summary>
    public async Task HandleAsync(OrderStockNotFoundEvent @event, string? internalNotificationEmail, string? internalNotificationPhone)
    {
        if (string.IsNullOrWhiteSpace(internalNotificationEmail) && string.IsNullOrWhiteSpace(internalNotificationPhone))
        {
            _logger.LogWarning("InternalNotification:Email ve Phone yapılandırılmamış, stok yok bildirimi atlanıyor. OrderId={OrderId}", @event.OrderId);
            return;
        }

        var failedSummary = string.Join("; ", @event.FailedItems.Select(i => $"Ürün {i.ProductId}: {i.Quantity} adet"));
        var message = $"Stok kalmadı / bulunamadı. Sipariş No: {@event.OrderId}, Yetersiz ürünler: {failedSummary}, Müşteri Email: {@event.Email}";

        if (!string.IsNullOrWhiteSpace(internalNotificationEmail))
        {
            await _repository.AddAsync(new NotificationEntity(@event.OrderId, NotificationChannel.Email, internalNotificationEmail.Trim(), message));
        }
        if (!string.IsNullOrWhiteSpace(internalNotificationPhone))
        {
            var smsMessage = $"Stok yetersiz! Sipariş: {@event.OrderId}";
            await _repository.AddAsync(new NotificationEntity(@event.OrderId, NotificationChannel.Sms, internalNotificationPhone.Trim(), smsMessage));
        }

        _logger.LogInformation("Stok yok bildirimi oluşturuldu: OrderId={OrderId}", @event.OrderId);
    }
}
