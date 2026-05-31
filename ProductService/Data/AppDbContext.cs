using Microsoft.EntityFrameworkCore;
using ProductService.Models;

namespace ProductService.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Product>  Products   => Set<Product>();
    public DbSet<Category> Categories => Set<Category>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ── Category ──────────────────────────────────────────────────────
        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Name).IsRequired().HasMaxLength(100);
            entity.HasIndex(c => c.Name).IsUnique()
                  .HasDatabaseName("IX_Categories_Name");
        });

        // ── Product ───────────────────────────────────────────────────────
        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(p => p.Id);

            entity.Property(p => p.Name).IsRequired().HasMaxLength(200);
            entity.Property(p => p.Price).HasPrecision(18, 2);
            entity.Property(p => p.SKU).IsRequired().HasMaxLength(50);

            // Unique SKU
            entity.HasIndex(p => p.SKU).IsUnique()
                  .HasDatabaseName("IX_Products_SKU");

            // ── Performance indexes ────────────────────────────────────
            // Used for filtering by category (most common query)
            entity.HasIndex(p => p.CategoryId)
                  .HasDatabaseName("IX_Products_CategoryId");

            // Used for filtering active products by category
            entity.HasIndex(p => new { p.CategoryId, p.IsActive })
                  .HasDatabaseName("IX_Products_CategoryId_IsActive");

            // Covering index for product listing query
            // Includes all columns needed → avoids table lookup (key lookup)
            entity.HasIndex(p => new { p.CategoryId, p.IsActive, p.Price })
                  .HasDatabaseName("IX_Products_Listing_Covering");

            // Stock index — for low stock queries
            entity.HasIndex(p => p.Stock)
                  .HasDatabaseName("IX_Products_Stock");

            // FK relationship
            entity.HasOne(p => p.Category)
                  .WithMany(c => c.Products)
                  .HasForeignKey(p => p.CategoryId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // ── Seed Categories ───────────────────────────────────────────────
        modelBuilder.Entity<Category>().HasData(
            new Category { Id = 1, Name = "Electronics",  Description = "Phones, laptops, gadgets",   IsActive = true, CreatedAt = DateTime.UtcNow },
            new Category { Id = 2, Name = "Clothing",     Description = "Men and women fashion",       IsActive = true, CreatedAt = DateTime.UtcNow },
            new Category { Id = 3, Name = "Books",        Description = "Technical and fiction books", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Category { Id = 4, Name = "Home & Kitchen",Description = "Kitchen and home appliances",IsActive = true, CreatedAt = DateTime.UtcNow }
        );
    }
}
