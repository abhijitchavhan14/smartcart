using Microsoft.EntityFrameworkCore;
using PaymentService.Models;

namespace PaymentService.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Amount).HasPrecision(18, 2);
            entity.Property(p => p.Status).HasConversion<string>();
            entity.Property(p => p.Method).HasConversion<string>();

            // Fast lookup by OrderId — used in Saga to find payment for an order
            entity.HasIndex(p => p.OrderId)
                  .HasDatabaseName("IX_Payments_OrderId");

            // Filter by user — payment history
            entity.HasIndex(p => p.UserId)
                  .HasDatabaseName("IX_Payments_UserId");

            // Filter by status — admin dashboard
            entity.HasIndex(p => p.Status)
                  .HasDatabaseName("IX_Payments_Status");

            // Unique per order — one payment per order
            entity.HasIndex(p => p.OrderId)
                  .IsUnique()
                  .HasDatabaseName("IX_Payments_OrderId_Unique");
        });
    }
}
