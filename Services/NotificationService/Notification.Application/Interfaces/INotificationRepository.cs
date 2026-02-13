using NotificationEntity = ECommerce.Notification.Domain.Entities.Notification;

namespace ECommerce.Notification.Application.Interfaces;

public interface INotificationRepository
{
    Task AddAsync(NotificationEntity notification);
    Task<IReadOnlyList<NotificationEntity>> GetAllAsync();
}
