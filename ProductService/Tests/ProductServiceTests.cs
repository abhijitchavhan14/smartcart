using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Moq;
using ProductService.Models;
using ProductService.Repositories;
using ProductService.Services;

namespace ProductService.Tests;

[TestClass]
public class ProductServiceTests
{
    private Mock<IProductRepository>  _mockProductRepo  = null!;
    private Mock<ICategoryRepository> _mockCategoryRepo = null!;
    private Mock<IDistributedCache>   _mockCache        = null!;
    private Mock<ILogger<ProductService.Services.ProductService>> _mockLogger = null!;
    private ProductService.Services.ProductService _service = null!;

    [TestInitialize]
    public void Setup()
    {
        _mockProductRepo  = new Mock<IProductRepository>();
        _mockCategoryRepo = new Mock<ICategoryRepository>();
        _mockCache        = new Mock<IDistributedCache>();
        _mockLogger       = new Mock<ILogger<ProductService.Services.ProductService>>();

        _service = new ProductService.Services.ProductService(
            _mockProductRepo.Object,
            _mockCategoryRepo.Object,
            _mockCache.Object,
            _mockLogger.Object);

        // Cache always returns null by default (cache miss)
        _mockCache.Setup(c => c.GetAsync(It.IsAny<string>(), default))
                  .ReturnsAsync((byte[]?)null);
    }

    // ── Create Product Tests ───────────────────────────────────────────────

    [TestMethod]
    public async Task CreateProduct_ValidRequest_ReturnsProductResponse()
    {
        // Arrange
        var request = new CreateProductRequest
        {
            Name       = "iPhone 15",
            Price      = 79999,
            Stock      = 50,
            SKU        = "APPL-IP15",
            CategoryId = 1
        };

        _mockCategoryRepo.Setup(r => r.ExistsAsync(1)).ReturnsAsync(true);
        _mockProductRepo.Setup(r => r.SKUExistsAsync("APPL-IP15")).ReturnsAsync(false);
        _mockProductRepo.Setup(r => r.CreateAsync(It.IsAny<Product>()))
                        .ReturnsAsync((Product p) =>
                        {
                            p.Id = 1;
                            p.Category = new Category { Id = 1, Name = "Electronics" };
                            return p;
                        });

        // Act
        var result = await _service.CreateProductAsync(request);

        // Assert
        Assert.IsNotNull(result);
        Assert.AreEqual("iPhone 15", result.Name);
        Assert.AreEqual(79999, result.Price);
        _mockProductRepo.Verify(r => r.CreateAsync(It.IsAny<Product>()), Times.Once);
    }

    [TestMethod]
    public async Task CreateProduct_InvalidCategory_ThrowsKeyNotFoundException()
    {
        // Arrange
        var request = new CreateProductRequest
        {
            Name = "Test", Price = 100, Stock = 10,
            SKU = "TEST-001", CategoryId = 999
        };

        _mockCategoryRepo.Setup(r => r.ExistsAsync(999)).ReturnsAsync(false);

        // Act & Assert
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _service.CreateProductAsync(request));

        _mockProductRepo.Verify(r => r.CreateAsync(It.IsAny<Product>()), Times.Never);
    }

    [TestMethod]
    public async Task CreateProduct_DuplicateSKU_ThrowsInvalidOperationException()
    {
        // Arrange
        var request = new CreateProductRequest
        {
            Name = "Test", Price = 100, Stock = 10,
            SKU = "EXISTING-SKU", CategoryId = 1
        };

        _mockCategoryRepo.Setup(r => r.ExistsAsync(1)).ReturnsAsync(true);
        _mockProductRepo.Setup(r => r.SKUExistsAsync("EXISTING-SKU")).ReturnsAsync(true);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CreateProductAsync(request));
    }

    // ── Get Product Tests ──────────────────────────────────────────────────

    [TestMethod]
    public async Task GetProductById_ExistingId_ReturnsProduct()
    {
        // Arrange
        var product = new Product
        {
            Id = 1, Name = "Test Product", Price = 999,
            Stock = 10, SKU = "TEST-001", IsActive = true,
            Category = new Category { Id = 1, Name = "Electronics" }
        };

        _mockProductRepo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(product);

        // Act
        var result = await _service.GetProductByIdAsync(1);

        // Assert
        Assert.IsNotNull(result);
        Assert.AreEqual(1, result.Id);
        Assert.AreEqual("Test Product", result.Name);
        Assert.IsTrue(result.InStock);
    }

    [TestMethod]
    public async Task GetProductById_NonExistent_ReturnsNull()
    {
        // Arrange
        _mockProductRepo.Setup(r => r.GetByIdAsync(999))
                        .ReturnsAsync((Product?)null);

        // Act
        var result = await _service.GetProductByIdAsync(999);

        // Assert
        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task GetProductById_OutOfStock_InStockIsFalse()
    {
        // Arrange
        var product = new Product
        {
            Id = 1, Name = "Out of Stock Item", Price = 500,
            Stock = 0, SKU = "OOS-001", IsActive = true,
            Category = new Category { Id = 1, Name = "Electronics" }
        };

        _mockProductRepo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(product);

        // Act
        var result = await _service.GetProductByIdAsync(1);

        // Assert
        Assert.IsNotNull(result);
        Assert.IsFalse(result.InStock);
    }
}
