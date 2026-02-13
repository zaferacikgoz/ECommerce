using Microsoft.Extensions.Logging;
using ECommerce.Shared.Contracts.Events;
using ECommerce.Notification.Application.Interfaces;
using ECommerce.Notification.Domain.Enums;
using NotificationEntity = ECommerce.Notification.Domain.Entities.Notification;

namespace ECommerce.Notification.Application.Handlers;

public class SendOrderNotificationHandler
{
    private readonly INotificationRepository _repository;
    private readonly ILogger<SendOrderNotificationHandler> _logger;

    public SendOrderNotificationHandler(
        INotificationRepository repository,
        ILogger<SendOrderNotificationHandler> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task HandleAsync(OrderStockReservedEvent @event)
    {
        var itemsSummary = string.Join(", ", @event.Items.Select(i => $"Ürün {i.ProductId}: {i.Quantity} adet"));
        var message = $"Siparişiniz alındı. Sipariş No: {@event.OrderId}. Ürünler: {itemsSummary}";

        // Email bildirimi
        await _repository.AddAsync(new NotificationEntity(@event.OrderId, NotificationChannel.Email, @event.Email, message));

        // SMS bildirimi (telefon varsa)
        if (!string.IsNullOrWhiteSpace(@event.PhoneNumber))
        {
            var smsMessage = $"Siparişiniz alındı. No: {@event.OrderId}";
            await _repository.AddAsync(new NotificationEntity(@event.OrderId, NotificationChannel.Sms, @event.PhoneNumber.Trim(), smsMessage));
        }

        _logger.LogInformation("Bildirim oluşturuldu: OrderId={OrderId}, Email={Email}, Sms={Phone}", @event.OrderId, @event.Email, @event.PhoneNumber ?? "-");
    }
}
