using Microsoft.Extensions.Logging;
using Moq;
using PaymentService.Models;
using PaymentService.Repositories;
using PaymentService.Saga;

namespace PaymentService.Tests;

[TestClass]
public class PaymentSagaTests
{
    private Mock<IPaymentRepository>   _mockRepo         = null!;
    private Mock<ICompensationService> _mockCompensation = null!;
    private Mock<IConfiguration>       _mockConfig       = null!;
    private Mock<ILogger<PaymentSaga>> _mockLogger       = null!;
    private PaymentSaga _saga = null!;

    [TestInitialize]
    public void Setup()
    {
        _mockRepo         = new Mock<IPaymentRepository>();
        _mockCompensation = new Mock<ICompensationService>();
        _mockConfig       = new Mock<IConfiguration>();
        _mockLogger       = new Mock<ILogger<PaymentSaga>>();

        // Setup config for RabbitMQ
        _mockConfig.Setup(c => c["RabbitMQ:Host"]).Returns("localhost");
        _mockConfig.Setup(c => c["RabbitMQ:Port"]).Returns("5672");
        _mockConfig.Setup(c => c["RabbitMQ:Username"]).Returns("guest");
        _mockConfig.Setup(c => c["RabbitMQ:Password"]).Returns("guest");

        _mockRepo.Setup(r => r.CreateAsync(It.IsAny<Payment>()))
                 .ReturnsAsync((Payment p) => { p.Id = 1; return p; });
        _mockRepo.Setup(r => r.UpdateAsync(It.IsAny<Payment>()))
                 .ReturnsAsync((Payment p) => p);

        _saga = new PaymentSaga(
            _mockRepo.Object,
            _mockCompensation.Object,
            _mockConfig.Object,
            _mockLogger.Object);
    }

    [TestMethod]
    public async Task ExecuteAsync_InvalidAmount_ThrowsAndCompensates()
    {
        // Arrange
        var request = new PaymentRequest
        {
            OrderId = 1,
            Amount  = -100, // invalid
            Method  = PaymentMethod.CreditCard
        };

        // Act & Assert
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(
            () => _saga.ExecuteAsync(request, "user1", "user@test.com"));

        // Compensation must be called
        _mockCompensation.Verify(
            c => c.CompensateAsync(It.IsAny<Payment>(), It.IsAny<string>()),
            Times.Once);
    }

    [TestMethod]
    public async Task ExecuteAsync_ExpiredCard_ThrowsAndCompensates()
    {
        // Arrange
        var request = new PaymentRequest
        {
            OrderId = 1,
            Amount  = 500,
            Method  = PaymentMethod.CreditCard,
            Card    = new CardDetails
            {
                CardNumber     = "4111111111111111",
                CardHolderName = "Test User",
                ExpiryMonth    = "01",
                ExpiryYear     = "20", // expired in 2020
                CVV            = "123"
            }
        };

        // Act & Assert
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(
            () => _saga.ExecuteAsync(request, "user1", "user@test.com"));

        _mockCompensation.Verify(
            c => c.CompensateAsync(It.IsAny<Payment>(), It.IsAny<string>()),
            Times.Once);
    }

    [TestMethod]
    public async Task ExecuteAsync_InvalidUPI_ThrowsAndCompensates()
    {
        // Arrange
        var request = new PaymentRequest
        {
            OrderId = 1,
            Amount  = 500,
            Method  = PaymentMethod.UPI,
            UpiId   = "invalidemail" // missing @ symbol
        };

        // Act & Assert
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(
            () => _saga.ExecuteAsync(request, "user1", "user@test.com"));

        _mockCompensation.Verify(
            c => c.CompensateAsync(It.IsAny<Payment>(), It.IsAny<string>()),
            Times.Once);
    }
}
