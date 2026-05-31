using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using ProductService.Models;
using ProductService.Repositories;

namespace ProductService.Services;

// ── Interface ──────────────────────────────────────────────────────────────────
public interface IProductService
{
    Task<PagedResponse<ProductResponse>>  GetProductsAsync(int page, int pageSize, int? categoryId, string? search);
    Task<ProductResponse?>                GetProductByIdAsync(int id);
    Task<ProductResponse>                 CreateProductAsync(CreateProductRequest request);
    Task<ProductResponse?>                UpdateProductAsync(int id, UpdateProductRequest request);
    Task<bool>                            DeleteProductAsync(int id);
    Task<List<ProductResponse>>           GetLowStockAsync(int threshold = 10);
    Task<List<CategoryResponse>>          GetCategoriesAsync();
    Task<CategoryResponse>                CreateCategoryAsync(CreateCategoryRequest request);
}

// ── Implementation ─────────────────────────────────────────────────────────────
public class ProductService : IProductService
{
    private readonly IProductRepository  _productRepo;
    private readonly ICategoryRepository _categoryRepo;
    private readonly IDistributedCache   _cache;
    private readonly ILogger<ProductService> _logger;

    // Cache keys
    private const string AllProductsCacheKey  = "products:all";
    private const string CategoriesCacheKey   = "categories:all";
    private static string ProductCacheKey(int id) => $"product:{id}";
    private static string CategoryProductsKey(int id) => $"products:category:{id}";

    // Cache duration
    private static readonly DistributedCacheEntryOptions CacheOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10),
        SlidingExpiration               = TimeSpan.FromMinutes(5)
    };

    public ProductService(
        IProductRepository productRepo,
        ICategoryRepository categoryRepo,
        IDistributedCache cache,
        ILogger<ProductService> logger)
    {
        _productRepo  = productRepo;
        _categoryRepo = categoryRepo;
        _cache        = cache;
        _logger       = logger;
    }

    // ── Get All Products — Cache-Aside Pattern ─────────────────────────────
    public async Task<PagedResponse<ProductResponse>> GetProductsAsync(
        int page, int pageSize, int? categoryId, string? search)
    {
        // Only cache first page with no filters — dynamic queries skip cache
        var cacheKey = BuildProductListCacheKey(page, pageSize, categoryId, search);
        var useCache = page == 1 && string.IsNullOrEmpty(search);

        if (useCache)
        {
            // 1. Check cache first
            var cached = await GetFromCacheAsync<PagedResponse<ProductResponse>>(cacheKey);
            if (cached != null)
            {
                _logger.LogInformation("Cache HIT for key: {Key}", cacheKey);
                return cached;
            }
        }

        _logger.LogInformation("Cache MISS — querying database");

        // 2. Cache miss → query DB
        var products   = await _productRepo.GetAllAsync(page, pageSize, categoryId, search);
        var totalCount = await _productRepo.GetCountAsync(categoryId, search);

        var response = new PagedResponse<ProductResponse>
        {
            Items      = products.Select(MapToResponse).ToList(),
            TotalCount = totalCount,
            Page       = page,
            PageSize   = pageSize
        };

        // 3. Store in cache
        if (useCache)
            await SetCacheAsync(cacheKey, response, CacheOptions);

        return response;
    }

    // ── Get Single Product — Cache-Aside ───────────────────────────────────
    public async Task<ProductResponse?> GetProductByIdAsync(int id)
    {
        var cacheKey = ProductCacheKey(id);

        // 1. Check cache
        var cached = await GetFromCacheAsync<ProductResponse>(cacheKey);
        if (cached != null)
        {
            _logger.LogInformation("Cache HIT for product: {Id}", id);
            return cached;
        }

        // 2. Cache miss → DB
        var product = await _productRepo.GetByIdAsync(id);
        if (product == null) return null;

        var response = MapToResponse(product);

        // 3. Store in cache
        await SetCacheAsync(cacheKey, response, CacheOptions);
        return response;
    }

    // ── Create Product ─────────────────────────────────────────────────────
    public async Task<ProductResponse> CreateProductAsync(CreateProductRequest request)
    {
        // Validate category exists
        if (!await _categoryRepo.ExistsAsync(request.CategoryId))
            throw new KeyNotFoundException($"Category {request.CategoryId} not found.");

        // Validate unique SKU
        if (await _productRepo.SKUExistsAsync(request.SKU))
            throw new InvalidOperationException($"SKU '{request.SKU}' already exists.");

        var product = new Product
        {
            Name        = request.Name.Trim(),
            Description = request.Description.Trim(),
            Price       = request.Price,
            Stock       = request.Stock,
            ImageUrl    = request.ImageUrl,
            SKU         = request.SKU.ToUpper().Trim(),
            CategoryId  = request.CategoryId,
            IsActive    = true
        };

        var created = await _productRepo.CreateAsync(product);

        // Invalidate cache — new product added
        await InvalidateProductCacheAsync(request.CategoryId);

        _logger.LogInformation("Product created: {Id} — {Name}", created.Id, created.Name);
        return MapToResponse(created);
    }

    // ── Update Product ─────────────────────────────────────────────────────
    public async Task<ProductResponse?> UpdateProductAsync(int id, UpdateProductRequest request)
    {
        var product = await _productRepo.GetByIdAsync(id);
        if (product == null) return null;

        // Apply only provided fields (partial update)
        if (request.Name        != null) product.Name        = request.Name.Trim();
        if (request.Description != null) product.Description = request.Description.Trim();
        if (request.Price       != null) product.Price       = request.Price.Value;
        if (request.Stock       != null) product.Stock       = request.Stock.Value;
        if (request.ImageUrl    != null) product.ImageUrl    = request.ImageUrl;
        if (request.CategoryId  != null) product.CategoryId  = request.CategoryId.Value;
        if (request.IsActive    != null) product.IsActive    = request.IsActive.Value;

        // Need a tracked entity for update
        var trackedProduct = await _productRepo.GetByIdAsync(id);
        if (trackedProduct == null) return null;

        // Copy updated fields
        trackedProduct.Name        = product.Name;
        trackedProduct.Description = product.Description;
        trackedProduct.Price       = product.Price;
        trackedProduct.Stock       = product.Stock;
        trackedProduct.ImageUrl    = product.ImageUrl;
        trackedProduct.CategoryId  = product.CategoryId;
        trackedProduct.IsActive    = product.IsActive;

        var updated = await _productRepo.UpdateAsync(trackedProduct);

        // Invalidate specific product cache + list cache
        await InvalidateProductCacheAsync(updated.CategoryId, id);

        _logger.LogInformation("Product updated: {Id}", id);
        return MapToResponse(updated);
    }

    // ── Delete Product ─────────────────────────────────────────────────────
    public async Task<bool> DeleteProductAsync(int id)
    {
        var product = await _productRepo.GetByIdAsync(id);
        if (product == null) return false;

        var result = await _productRepo.DeleteAsync(id);

        if (result)
            await InvalidateProductCacheAsync(product.CategoryId, id);

        return result;
    }

    // ── Low Stock ──────────────────────────────────────────────────────────
    public async Task<List<ProductResponse>> GetLowStockAsync(int threshold = 10)
    {
        var products = await _productRepo.GetLowStockAsync(threshold);
        return products.Select(MapToResponse).ToList();
    }

    // ── Categories ─────────────────────────────────────────────────────────
    public async Task<List<CategoryResponse>> GetCategoriesAsync()
    {
        // Cache categories — they rarely change
        var cached = await GetFromCacheAsync<List<CategoryResponse>>(CategoriesCacheKey);
        if (cached != null) return cached;

        var categories = await _categoryRepo.GetAllAsync();
        var response   = categories.Select(c => new CategoryResponse
        {
            Id           = c.Id,
            Name         = c.Name,
            Description  = c.Description,
            ProductCount = c.Products.Count(p => p.IsActive)
        }).ToList();

        await SetCacheAsync(CategoriesCacheKey, response,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1)
            });

        return response;
    }

    public async Task<CategoryResponse> CreateCategoryAsync(CreateCategoryRequest request)
    {
        var category = new Category
        {
            Name        = request.Name.Trim(),
            Description = request.Description.Trim(),
            IsActive    = true
        };

        var created = await _categoryRepo.CreateAsync(category);

        // Invalidate categories cache
        await _cache.RemoveAsync(CategoriesCacheKey);

        return new CategoryResponse
        {
            Id          = created.Id,
            Name        = created.Name,
            Description = created.Description
        };
    }

    // ── Private Cache Helpers ──────────────────────────────────────────────

    private async Task<T?> GetFromCacheAsync<T>(string key)
    {
        try
        {
            var cached = await _cache.GetStringAsync(key);
            if (cached == null) return default;
            return JsonSerializer.Deserialize<T>(cached);
        }
        catch (Exception ex)
        {
            // Cache failure should never break the app — log and continue
            _logger.LogWarning(ex, "Cache GET failed for key: {Key}", key);
            return default;
        }
    }

    private async Task SetCacheAsync<T>(string key, T value, DistributedCacheEntryOptions options)
    {
        try
        {
            var json = JsonSerializer.Serialize(value);
            await _cache.SetStringAsync(key, json, options);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Cache SET failed for key: {Key}", key);
        }
    }

    private async Task InvalidateProductCacheAsync(int categoryId, int? productId = null)
    {
        var tasks = new List<Task>
        {
            _cache.RemoveAsync(AllProductsCacheKey),
            _cache.RemoveAsync(CategoryProductsKey(categoryId)),
            _cache.RemoveAsync(BuildProductListCacheKey(1, 10, categoryId, null)),
            _cache.RemoveAsync(BuildProductListCacheKey(1, 10, null, null)),
        };

        if (productId.HasValue)
            tasks.Add(_cache.RemoveAsync(ProductCacheKey(productId.Value)));

        await Task.WhenAll(tasks);
    }

    private static string BuildProductListCacheKey(
        int page, int pageSize, int? categoryId, string? search) =>
        $"products:list:{page}:{pageSize}:{categoryId ?? 0}:{search ?? "all"}";

    // ── Mapper ─────────────────────────────────────────────────────────────
    private static ProductResponse MapToResponse(Product p) => new()
    {
        Id           = p.Id,
        Name         = p.Name,
        Description  = p.Description,
        Price        = p.Price,
        Stock        = p.Stock,
        ImageUrl     = p.ImageUrl,
        SKU          = p.SKU,
        IsActive     = p.IsActive,
        CategoryName = p.Category?.Name ?? string.Empty,
        CategoryId   = p.CategoryId,
        CreatedAt    = p.CreatedAt,
        UpdatedAt    = p.UpdatedAt
    };
}
