using Microsoft.EntityFrameworkCore;
using ECommerce.Notification.Application.Interfaces;
using ECommerce.Notification.Infrastructure.Data;
using NotificationEntity = ECommerce.Notification.Domain.Entities.Notification;

namespace ECommerce.Notification.Infrastructure.Persistence;

public class NotificationRepository : INotificationRepository
{
    private readonly NotificationDbContext _context;

    public NotificationRepository(NotificationDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(NotificationEntity notification)
    {
        await _context.Notifications.AddAsync(notification);
        await _context.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<NotificationEntity>> GetAllAsync()
    {
        return await _context.Notifications.OrderByDescending(n => n.CreatedAt).ToListAsync();
    }
}
