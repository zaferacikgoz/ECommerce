using ECommerce.Notification.Domain.Enums;

namespace ECommerce.Notification.Domain.Entities;

public class Notification
{
    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public NotificationChannel Channel { get; private set; }
    public string Recipient { get; private set; } = null!;  // Email adresi veya telefon numarası
    public string Message { get; private set; } = null!;
    public bool IsSent { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? SentAt { get; private set; }

    private Notification() { }

    public Notification(Guid orderId, NotificationChannel channel, string recipient, string message)
    {
        Id = Guid.NewGuid();
        OrderId = orderId;
        Channel = channel;
        Recipient = recipient;
        Message = message;
        IsSent = false;
        CreatedAt = DateTime.UtcNow;
    }

    public void MarkAsSent()
    {
        IsSent = true;
        SentAt = DateTime.UtcNow;
    }
}