//using Microsoft.EntityFrameworkCore;
//using Microsoft.Extensions.Logging;
//using Microsoft.VisualStudio.TestTools.UnitTesting;
//using Moq;
//using OrderService.Data;
//using OrderService.Models;
//using OrderService.Repositories;
//using OrderService.Services;

//namespace OrderService.Tests;

//[TestClass]
//public class OrderServiceTests
//{
//    private Mock<IOrderRepository>  _mockOrderRepo  = null!;
//    private Mock<IOutboxRepository> _mockOutboxRepo = null!;
//    private Mock<ILogger<OrderService.Services.OrderService>> _mockLogger = null!;
//    private AppDbContext _db = null!;
//    private OrderService.Services.OrderService _service = null!;

//    [TestInitialize]
//    public void Setup()
//    {
//        _mockOrderRepo  = new Mock<IOrderRepository>();
//        _mockOutboxRepo = new Mock<IOutboxRepository>();
//        _mockLogger     = new Mock<ILogger<OrderService.Services.OrderService>>();

//        // Use in-memory DB for transaction tests
//        var options = new DbContextOptionsBuilder<AppDbContext>()
//            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
//            .Options;
//        _db = new AppDbContext(options);

//        _service = new OrderService.Services.OrderService(
//            _mockOrderRepo.Object,
//            _mockOutboxRepo.Object,
//            _db,
//            _mockLogger.Object);
//    }

//    // ── Idempotency Tests ──────────────────────────────────────────────────

//    [TestMethod]
//    public async Task PlaceOrder_DuplicateIdempotencyKey_ReturnsSameOrder()
//    {
//        // Arrange — existing order with same key
//        var existingOrder = new Order
//        {
//            Id             = 1,
//            UserId         = "user123",
//            IdempotencyKey = "key-abc-123",
//            Status         = OrderStatus.Pending,
//            Items          = new List<OrderItem>()
//        };

//        _mockOrderRepo
//            .Setup(r => r.GetByIdempotencyKeyAsync("key-abc-123"))
//            .ReturnsAsync(existingOrder);

//        var request = new OrderRequest
//        {
//            Items           = new List<OrderItemRequest> { new() { ProductId = 1, Quantity = 2 } },
//            ShippingAddress = "Mumbai, India"
//        };

//        // Act
//        var result = await _service.PlaceOrderAsync(
//            request, "key-abc-123", "user123", "test@test.com");

//        // Assert — returned existing, did NOT create new
//        Assert.AreEqual(1, result.Id);
//        _mockOrderRepo.Verify(r => r.SaveAsync(It.IsAny<Order>()), Times.Never);
//        _mockOutboxRepo.Verify(r => r.SaveAsync(It.IsAny<OutboxEvent>()), Times.Never);
//    }

//    [TestMethod]
//    public async Task PlaceOrder_ValidRequest_CreatesOrderAndOutboxEvent()
//    {
//        // Arrange — no existing order for this key
//        _mockOrderRepo
//            .Setup(r => r.GetByIdempotencyKeyAsync(It.IsAny<string>()))
//            .ReturnsAsync((Order?)null);

//        _mockOrderRepo
//            .Setup(r => r.SaveAsync(It.IsAny<Order>()))
//            .Returns(Task.CompletedTask);

//        _mockOutboxRepo
//            .Setup(r => r.SaveAsync(It.IsAny<OutboxEvent>()))
//            .Returns(Task.CompletedTask);

//        var request = new OrderRequest
//        {
//            Items           = new List<OrderItemRequest> { new() { ProductId = 1, Quantity = 1 } },
//            ShippingAddress = "Mumbai, India"
//        };

//        // Act
//        var result = await _service.PlaceOrderAsync(
//            request, "new-key-xyz", "user456", "user@test.com");

//        // Assert
//        Assert.IsNotNull(result);
//        Assert.AreEqual("Pending", result.Status);
//    }

//    [TestMethod]
//    public async Task CancelOrder_NonPendingOrder_ThrowsInvalidOperationException()
//    {
//        // Arrange — order already shipped
//        var shippedOrder = new Order
//        {
//            Id     = 1,
//            UserId = "user123",
//            Status = OrderStatus.Shipped,
//            Items  = new List<OrderItem>()
//        };

//        _mockOrderRepo
//            .Setup(r => r.GetByIdAsync(1))
//            .ReturnsAsync(shippedOrder);

//        // Act & Assert
//        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
//            () => _service.CancelOrderAsync(1, "user123"));

//        StringAssert.Contains(ex.Message, "Cannot cancel");
//    }

//    [TestMethod]
//    public async Task GetOrder_DifferentUser_ReturnsNull()
//    {
//        // Arrange — order belongs to user123
//        var order = new Order
//        {
//            Id     = 1,
//            UserId = "user123",
//            Status = OrderStatus.Pending,
//            Items  = new List<OrderItem>()
//        };

//        _mockOrderRepo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(order);

//        // Act — user456 tries to access user123's order
//        var result = await _service.GetOrderAsync(1, "user456");

//        // Assert — returns null, not the order
//        Assert.IsNull(result);
//    }
//}
