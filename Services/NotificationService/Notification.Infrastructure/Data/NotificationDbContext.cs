using Microsoft.EntityFrameworkCore;
using ECommerce.Notification.Domain.Entities;

namespace ECommerce.Notification.Infrastructure.Data;

public class NotificationDbContext : DbContext
{
    public NotificationDbContext(DbContextOptions<NotificationDbContext> options) : base(options) { }

    public DbSet<Domain.Entities.Notification> Notifications { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Domain.Entities.Notification>(entity =>
        {
            entity.ToTable("Notifications");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.OrderId).IsRequired();
            entity.Property(e => e.Channel).IsRequired();
            entity.Property(e => e.Recipient).IsRequired().HasMaxLength(256);
            entity.Property(e => e.Message).IsRequired().HasMaxLength(1000);
            entity.Property(e => e.IsSent).IsRequired();
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.Property(e => e.SentAt);
        });
    }
}