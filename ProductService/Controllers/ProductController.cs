using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductService.Models;
using ProductService.Services;

namespace ProductService.Controllers;

[ApiController]
[Route("api/v1/products")]
[Produces("application/json")]
public class ProductController : ControllerBase
{
    private readonly IProductService _productService;
    private readonly ILogger<ProductController> _logger;

    public ProductController(IProductService productService, ILogger<ProductController> logger)
    {
        _productService = productService;
        _logger         = logger;
    }

    // ── GET /api/v1/products ────────────────────────────────────────────────
    /// <summary>Get all products (paginated) — Public</summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetProducts(
        [FromQuery] int    page       = 1,
        [FromQuery] int    pageSize   = 10,
        [FromQuery] int?   categoryId = null,
        [FromQuery] string? search    = null)
    {
        if (page < 1)     page     = 1;
        if (pageSize > 50) pageSize = 50; // max 50 per page

        var result = await _productService.GetProductsAsync(page, pageSize, categoryId, search);
        return Ok(ApiResponse<PagedResponse<ProductResponse>>.Ok(result));
    }

    // ── GET /api/v1/products/{id} ───────────────────────────────────────────
    /// <summary>Get single product by ID — Public</summary>
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetProduct(int id)
    {
        var product = await _productService.GetProductByIdAsync(id);
        if (product == null)
            return NotFound(ApiResponse<object>.Fail($"Product {id} not found."));

        return Ok(ApiResponse<ProductResponse>.Ok(product));
    }

    // ── POST /api/v1/products ───────────────────────────────────────────────
    /// <summary>Create product — Admin or Seller only</summary>
    [HttpPost]
    [Authorize(Roles = "Admin,Seller")]
    public async Task<IActionResult> CreateProduct([FromBody] CreateProductRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<object>.Fail(GetModelErrors()));

        try
        {
            var product = await _productService.CreateProductAsync(request);
            return CreatedAtAction(
                nameof(GetProduct),
                new { id = product.Id },
                ApiResponse<ProductResponse>.Ok(product, "Product created successfully."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ApiResponse<object>.Fail(ex.Message));
        }
    }

    // ── PUT /api/v1/products/{id} ───────────────────────────────────────────
    /// <summary>Update product — Admin or Seller only</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin,Seller")]
    public async Task<IActionResult> UpdateProduct(
        int id, [FromBody] UpdateProductRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<object>.Fail(GetModelErrors()));

        var product = await _productService.UpdateProductAsync(id, request);
        if (product == null)
            return NotFound(ApiResponse<object>.Fail($"Product {id} not found."));

        return Ok(ApiResponse<ProductResponse>.Ok(product, "Product updated successfully."));
    }

    // ── DELETE /api/v1/products/{id} ────────────────────────────────────────
    /// <summary>Soft delete product — Admin only</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteProduct(int id)
    {
        var result = await _productService.DeleteProductAsync(id);
        if (!result)
            return NotFound(ApiResponse<object>.Fail($"Product {id} not found."));

        return Ok(ApiResponse<object>.Ok(new { }, "Product deleted successfully."));
    }

    // ── GET /api/v1/products/low-stock ──────────────────────────────────────
    /// <summary>Get low stock products — Admin only</summary>
    [HttpGet("low-stock")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetLowStock([FromQuery] int threshold = 10)
    {
        var products = await _productService.GetLowStockAsync(threshold);
        return Ok(ApiResponse<List<ProductResponse>>.Ok(products));
    }

    // ── GET /api/v1/products/categories ────────────────────────────────────
    /// <summary>Get all categories — Public</summary>
    [HttpGet("categories")]
    [AllowAnonymous]
    public async Task<IActionResult> GetCategories()
    {
        var categories = await _productService.GetCategoriesAsync();
        return Ok(ApiResponse<List<CategoryResponse>>.Ok(categories));
    }

    // ── POST /api/v1/products/categories ───────────────────────────────────
    /// <summary>Create category — Admin only</summary>
    [HttpPost("categories")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateCategory([FromBody] CreateCategoryRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<object>.Fail(GetModelErrors()));

        var category = await _productService.CreateCategoryAsync(request);
        return CreatedAtAction(
            nameof(GetCategories),
            ApiResponse<CategoryResponse>.Ok(category, "Category created."));
    }

    private string GetModelErrors() =>
        string.Join(", ", ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage));
}
