using Microsoft.EntityFrameworkCore;
using ProductService.Data;
using ProductService.Models;

namespace ProductService.Repositories;

// ── Interface ──────────────────────────────────────────────────────────────────
public interface IProductRepository
{
    Task<List<Product>>  GetAllAsync(int page, int pageSize, int? categoryId, string? search);
    Task<int>            GetCountAsync(int? categoryId, string? search);
    Task<Product?>       GetByIdAsync(int id);
    Task<Product?>       GetBySKUAsync(string sku);
    Task<bool>           SKUExistsAsync(string sku);
    Task<Product>        CreateAsync(Product product);
    Task<Product>        UpdateAsync(Product product);
    Task<bool>           DeleteAsync(int id);
    Task<List<Product>>  GetLowStockAsync(int threshold = 10);
    Task<bool>           UpdateStockAsync(int productId, int quantity);
}

// ── Interface ──────────────────────────────────────────────────────────────────
public interface ICategoryRepository
{
    Task<List<Category>> GetAllAsync();
    Task<Category?>      GetByIdAsync(int id);
    Task<Category>       CreateAsync(Category category);
    Task<bool>           ExistsAsync(int id);
}

// ── Product Repository ─────────────────────────────────────────────────────────
public class ProductRepository : IProductRepository
{
    private readonly AppDbContext _db;

    public ProductRepository(AppDbContext db) => _db = db;

    public async Task<List<Product>> GetAllAsync(
        int page, int pageSize, int? categoryId, string? search)
    {
        var query = _db.Products
                       .AsNoTracking()
                       .Include(p => p.Category)
                       .Where(p => p.IsActive);

        // Filter by category — uses IX_Products_CategoryId_IsActive index
        if (categoryId.HasValue)
            query = query.Where(p => p.CategoryId == categoryId.Value);

        // Search by name
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p => p.Name.Contains(search) ||
                                     p.Description.Contains(search));

        // Pagination
        return await query
            .OrderBy(p => p.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
    }

    public async Task<int> GetCountAsync(int? categoryId, string? search)
    {
        var query = _db.Products.Where(p => p.IsActive);

        if (categoryId.HasValue)
            query = query.Where(p => p.CategoryId == categoryId.Value);

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p => p.Name.Contains(search));

        return await query.CountAsync();
    }

    public async Task<Product?> GetByIdAsync(int id) =>
        await _db.Products
                 .AsNoTracking()
                 .Include(p => p.Category)
                 .FirstOrDefaultAsync(p => p.Id == id && p.IsActive);

    public async Task<Product?> GetBySKUAsync(string sku) =>
        await _db.Products
                 .AsNoTracking()
                 .FirstOrDefaultAsync(p => p.SKU == sku.ToUpper());

    public async Task<bool> SKUExistsAsync(string sku) =>
        await _db.Products.AnyAsync(p => p.SKU == sku.ToUpper());

    public async Task<Product> CreateAsync(Product product)
    {
        product.SKU       = product.SKU.ToUpper();
        product.CreatedAt = DateTime.UtcNow;
        product.UpdatedAt = DateTime.UtcNow;

        _db.Products.Add(product);
        await _db.SaveChangesAsync();
        return product;
    }

    public async Task<Product> UpdateAsync(Product product)
    {
        product.UpdatedAt = DateTime.UtcNow;
        _db.Products.Update(product);
        await _db.SaveChangesAsync();
        return product;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var product = await _db.Products.FindAsync(id);
        if (product == null) return false;

        // Soft delete — never hard delete products
        product.IsActive  = false;
        product.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<List<Product>> GetLowStockAsync(int threshold = 10) =>
        await _db.Products
                 .AsNoTracking()
                 .Where(p => p.IsActive && p.Stock <= threshold)
                 .OrderBy(p => p.Stock)
                 .ToListAsync();

    // Used by OrderService to reduce stock when order is placed
    public async Task<bool> UpdateStockAsync(int productId, int quantity)
    {
        var product = await _db.Products.FindAsync(productId);
        if (product == null || product.Stock < quantity) return false;

        product.Stock    -= quantity;
        product.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return true;
    }
}

// ── Category Repository ────────────────────────────────────────────────────────
public class CategoryRepository : ICategoryRepository
{
    private readonly AppDbContext _db;

    public CategoryRepository(AppDbContext db) => _db = db;

    public async Task<List<Category>> GetAllAsync() =>
        await _db.Categories
                 .AsNoTracking()
                 .Where(c => c.IsActive)
                 .Include(c => c.Products.Where(p => p.IsActive))
                 .OrderBy(c => c.Name)
                 .ToListAsync();

    public async Task<Category?> GetByIdAsync(int id) =>
        await _db.Categories
                 .AsNoTracking()
                 .Include(c => c.Products.Where(p => p.IsActive))
                 .FirstOrDefaultAsync(c => c.Id == id && c.IsActive);

    public async Task<Category> CreateAsync(Category category)
    {
        category.CreatedAt = DateTime.UtcNow;
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();
        return category;
    }

    public async Task<bool> ExistsAsync(int id) =>
        await _db.Categories.AnyAsync(c => c.Id == id && c.IsActive);
}
