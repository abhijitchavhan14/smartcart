using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using PaymentService.Models;
using PaymentService.Repositories;

namespace PaymentService.Saga;

/// <summary>
/// Orchestrates the payment Saga:
///
/// SUCCESS PATH:
///   Step 1: Validate payment details
///   Step 2: Process payment (call gateway / simulate)
///   Step 3: Save payment record as Succeeded
///   Step 4: Publish PaymentSucceeded → Order confirmed, stock deducted
///
/// FAILURE PATH (Compensation):
///   Step 1: Payment fails at any step
///   Step 2: Save payment as Failed
///   Step 3: CompensationService publishes PaymentFailed
///   Step 4: OrderService cancels order, InventoryService releases stock
/// </summary>
public interface IPaymentSaga
{
    Task<Payment> ExecuteAsync(PaymentRequest request, string userId, string userEmail);
}

public class PaymentSaga : IPaymentSaga
{
    private readonly IPaymentRepository  _paymentRepo;
    private readonly ICompensationService _compensation;
    private readonly IConfiguration      _config;
    private readonly ILogger<PaymentSaga> _logger;
    private const string ExchangeName = "smartcart";

    public PaymentSaga(
        IPaymentRepository paymentRepo,
        ICompensationService compensation,
        IConfiguration config,
        ILogger<PaymentSaga> logger)
    {
        _paymentRepo  = paymentRepo;
        _compensation = compensation;
        _config       = config;
        _logger       = logger;
    }

    public async Task<Payment> ExecuteAsync(
        PaymentRequest request, string userId, string userEmail)
    {
        _logger.LogInformation(
            "Payment Saga started. OrderId: {OrderId}, Amount: {Amount}",
            request.OrderId, request.Amount);

        // ── Step 1: Create pending payment record ─────────────────────────
        var payment = await _paymentRepo.CreateAsync(new Payment
        {
            OrderId   = request.OrderId,
            UserId    = userId,
            UserEmail = userEmail,
            Amount    = request.Amount,
            Method    = request.Method,
            Status    = PaymentStatus.Pending,
        });

        try
        {
            // ── Step 2: Validate ──────────────────────────────────────────
            ValidatePayment(request);

            // ── Step 3: Process payment (simulate gateway call) ───────────
            var transactionId = await ProcessPaymentAsync(request);

            // ── Step 4: Save as succeeded ─────────────────────────────────
            payment.Status        = PaymentStatus.Succeeded;
            payment.TransactionId = transactionId;
            await _paymentRepo.UpdateAsync(payment);

            // ── Step 5: Publish PaymentSucceeded event ────────────────────
            await PublishSuccessEventAsync(payment);

            _logger.LogInformation(
                "Payment Saga succeeded. PaymentId: {Id}, TxnId: {TxnId}",
                payment.Id, transactionId);

            return payment;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Payment Saga failed. PaymentId: {Id}. Starting compensation.",
                payment.Id);

            // ── Compensation: Save as failed + publish PaymentFailed ──────
            payment.Status        = PaymentStatus.Failed;
            payment.FailureReason = ex.Message;
            payment.RetryCount++;
            await _paymentRepo.UpdateAsync(payment);

            // Trigger compensation — OrderService will cancel the order
            await _compensation.CompensateAsync(payment, ex.Message);

            throw; // re-throw so controller returns 400
        }
    }

    // ── Step 2: Validation ────────────────────────────────────────────────────
    private static void ValidatePayment(PaymentRequest request)
    {
        if (request.Amount <= 0)
            throw new InvalidOperationException("Payment amount must be greater than zero.");

        if (request.Method == PaymentMethod.CreditCard ||
            request.Method == PaymentMethod.DebitCard)
        {
            if (request.Card == null)
                throw new InvalidOperationException("Card details are required.");

            // Validate card number length (basic)
            var cardNumber = request.Card.CardNumber.Replace(" ", "");
            if (cardNumber.Length < 13 || cardNumber.Length > 19)
                throw new InvalidOperationException("Invalid card number.");

            // Check expiry
            if (!int.TryParse(request.Card.ExpiryYear, out var year) ||
                !int.TryParse(request.Card.ExpiryMonth, out var month))
                throw new InvalidOperationException("Invalid expiry date.");

            var expiry = new DateTime(2000 + year, month, 1).AddMonths(1);
            if (expiry < DateTime.UtcNow)
                throw new InvalidOperationException("Card has expired.");
        }

        if (request.Method == PaymentMethod.UPI)
        {
            if (string.IsNullOrWhiteSpace(request.UpiId) || !request.UpiId.Contains('@'))
                throw new InvalidOperationException("Invalid UPI ID.");
        }
    }

    // ── Step 3: Process payment (simulated gateway) ───────────────────────────
    private async Task<string> ProcessPaymentAsync(PaymentRequest request)
    {
        // Simulate network latency of payment gateway
        await Task.Delay(500);

        // Simulate ~5% failure rate for realistic testing
        var random = new Random();
        if (random.Next(1, 21) == 1) // 1 in 20 chance
            throw new InvalidOperationException(
                "Payment gateway timeout. Please try again.");

        // Generate fake transaction ID
        return $"TXN{DateTime.UtcNow:yyyyMMddHHmmss}{random.Next(1000, 9999)}";
    }

    // ── Step 5: Publish success event to RabbitMQ ────────────────────────────
    private async Task PublishSuccessEventAsync(Payment payment)
    {
        IConnection? connection = null;
        IModel? channel         = null;

        try
        {
            var factory = new ConnectionFactory
            {
                HostName               = _config["RabbitMQ:Host"]     ?? "localhost",
                Port                   = int.Parse(_config["RabbitMQ:Port"] ?? "5672"),
                UserName               = _config["RabbitMQ:Username"] ?? "guest",
                Password               = _config["RabbitMQ:Password"] ?? "guest",
                DispatchConsumersAsync = true
            };

            connection = factory.CreateConnection("SmartCart.PaymentSaga");
            channel    = connection.CreateModel();
            channel.ExchangeDeclare(ExchangeName, ExchangeType.Topic, durable: true);

            var eventData  = new PaymentSucceededEvent(
                PaymentId: payment.Id,
                OrderId:   payment.OrderId,
                UserId:    payment.UserId,
                UserEmail: payment.UserEmail,
                Amount:    payment.Amount,
                PaidAt:    DateTime.UtcNow
            );

            var body       = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(eventData));
            var properties = channel.CreateBasicProperties();
            properties.Persistent  = true;
            properties.ContentType = "application/json";

            channel.BasicPublish(ExchangeName, "PaymentSucceeded", properties, body);

            _logger.LogInformation(
                "PaymentSucceeded event published. OrderId: {OrderId}", payment.OrderId);

            await Task.CompletedTask;
        }
        finally
        {
            channel?.Close();    channel?.Dispose();
            connection?.Close(); connection?.Dispose();
        }
    }
}
