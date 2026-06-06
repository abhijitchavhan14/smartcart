using Microsoft.EntityFrameworkCore;
using OrderService.Models;

namespace OrderService.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Order>      Orders      => Set<Order>();
    public DbSet<OrderItem>  OrderItems  => Set<OrderItem>();
    public DbSet<OutboxEvent> OutboxEvents => Set<OutboxEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ── Order ─────────────────────────────────────────────────────────
        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.Property(o => o.TotalAmount).HasPrecision(18, 2);
            entity.Property(o => o.Status)
                  .HasConversion<string>(); // store as string in DB

            // Unique idempotency key — prevents duplicate orders
            entity.HasIndex(o => o.IdempotencyKey)
                  .IsUnique()
                  .HasDatabaseName("IX_Orders_IdempotencyKey");

            // Fast lookup for order history per user
            entity.HasIndex(o => o.UserId)
                  .HasDatabaseName("IX_Orders_UserId");

            // Filter by status (admin view, order tracking)
            entity.HasIndex(o => o.Status)
                  .HasDatabaseName("IX_Orders_Status");

            // Composite — user's orders by status
            entity.HasIndex(o => new { o.UserId, o.Status })
                  .HasDatabaseName("IX_Orders_UserId_Status");
        });

        // ── OrderItem ─────────────────────────────────────────────────────
        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.HasKey(oi => oi.Id);
            entity.Property(oi => oi.UnitPrice).HasPrecision(18, 2);
            entity.Ignore(oi => oi.TotalPrice); // computed, not stored

            entity.HasOne(oi => oi.Order)
                  .WithMany(o => o.Items)
                  .HasForeignKey(oi => oi.OrderId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(oi => oi.OrderId)
                  .HasDatabaseName("IX_OrderItems_OrderId");
        });

        // ── OutboxEvent ───────────────────────────────────────────────────
        modelBuilder.Entity<OutboxEvent>(entity =>
        {
            entity.HasKey(e => e.Id);

            // OutboxProcessor polls unprocessed events — this index is critical
            entity.HasIndex(e => e.IsProcessed)
                  .HasDatabaseName("IX_OutboxEvents_IsProcessed");

            // Composite — unprocessed events ordered by creation
            entity.HasIndex(e => new { e.IsProcessed, e.CreatedAt })
                  .HasDatabaseName("IX_OutboxEvents_IsProcessed_CreatedAt");
        });
    }
}
