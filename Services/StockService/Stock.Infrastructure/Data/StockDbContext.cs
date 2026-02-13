using Microsoft.EntityFrameworkCore;
using ECommerce.Stock.Domain.Entities;

namespace ECommerce.Stock.Infrastructure.Data;

public class StockDbContext : DbContext
{
    public StockDbContext(DbContextOptions<StockDbContext> options) : base(options) { }

    public DbSet<StockItem> StockItems { get; set; }
    public DbSet<ProcessedOrderEvent> ProcessedOrderEvents { get; set; }
    public DbSet<StockReservation> StockReservations { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<StockItem>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.ProductId).IsRequired();
            entity.Property(e => e.Sku).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Quantity).IsRequired();
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.Property(e => e.UpdatedAt);
            entity.HasIndex(e => e.ProductId).IsUnique();
        });

        modelBuilder.Entity<ProcessedOrderEvent>(entity =>
        {
            entity.HasKey(e => e.OrderId);
            entity.Property(e => e.OrderId).ValueGeneratedNever();
            entity.Property(e => e.ProcessedAt).IsRequired();
        });

        modelBuilder.Entity<StockReservation>(entity =>
        {
            entity.HasKey(e => new { e.OrderId, e.ProductId });
            entity.Property(e => e.Quantity).IsRequired();
        });
    }
}