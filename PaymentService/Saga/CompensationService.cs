using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using PaymentService.Models;

namespace PaymentService.Saga;

/// <summary>
/// Handles compensation (rollback) logic when payment fails.
/// Publishes PaymentFailed event so downstream services can compensate:
///   - OrderService: Cancel the order
///   - InventoryService (future): Release reserved stock
/// </summary>
public interface ICompensationService
{
    Task CompensateAsync(Payment payment, string reason);
}

public class CompensationService : ICompensationService
{
    private readonly IConfiguration _config;
    private readonly ILogger<CompensationService> _logger;
    private const string ExchangeName = "smartcart";

    public CompensationService(IConfiguration config, ILogger<CompensationService> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task CompensateAsync(Payment payment, string reason)
    {
        _logger.LogWarning(
            "Compensating payment. OrderId: {OrderId}, Reason: {Reason}",
            payment.OrderId, reason);

        // Publish PaymentFailed event to RabbitMQ
        // Downstream services (Order, Notification) will react:
        //   OrderService     → Cancel order, release reserved stock
        //   NotificationService → Send failure email to customer
        await PublishEventAsync("PaymentFailed", new PaymentFailedEvent(
            PaymentId: payment.Id,
            OrderId:   payment.OrderId,
            UserId:    payment.UserId,
            UserEmail: payment.UserEmail,
            Reason:    reason,
            FailedAt:  DateTime.UtcNow
        ));

        _logger.LogInformation(
            "Compensation event published. OrderId: {OrderId}", payment.OrderId);
    }

    private async Task PublishEventAsync<T>(string eventType, T eventData)
    {
        IConnection? connection = null;
        IModel? channel = null;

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

            connection = factory.CreateConnection("SmartCart.CompensationService");
            channel    = connection.CreateModel();

            channel.ExchangeDeclare(ExchangeName, ExchangeType.Topic, durable: true);

            var body       = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(eventData));
            var properties = channel.CreateBasicProperties();
            properties.Persistent  = true;
            properties.ContentType = "application/json";

            channel.BasicPublish(ExchangeName, eventType, properties, body);

            _logger.LogInformation(
                "Published compensation event: {EventType}", eventType);

            await Task.CompletedTask;
        }
        finally
        {
            channel?.Close();    channel?.Dispose();
            connection?.Close(); connection?.Dispose();
        }
    }
}
