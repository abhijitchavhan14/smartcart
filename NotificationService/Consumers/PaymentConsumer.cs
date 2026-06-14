using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using NotificationService.Models;
using NotificationService.Services;

namespace NotificationService.Consumers;

/// <summary>
/// Listens to payment events from RabbitMQ.
/// Sends payment confirmation or failure email.
/// </summary>
public class PaymentConsumer : BackgroundService
{
    private readonly IRabbitMQConnection   _rabbitMQ;
    private readonly IEmailService         _emailService;
    private readonly IEmailTemplateService _templates;
    private readonly ILogger<PaymentConsumer> _logger;

    private const string ExchangeName = "smartcart";

    // Two separate queues for succeeded and failed
    private const string SucceededQueue = "notification.payment.succeeded";
    private const string FailedQueue    = "notification.payment.failed";

    public PaymentConsumer(
        IRabbitMQConnection rabbitMQ,
        IEmailService emailService,
        IEmailTemplateService templates,
        ILogger<PaymentConsumer> logger)
    {
        _rabbitMQ     = rabbitMQ;
        _emailService = emailService;
        _templates    = templates;
        _logger       = logger;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var channel = _rabbitMQ.CreateChannel();

        // Declare exchange
        channel.ExchangeDeclare(
            exchange: ExchangeName,
            type:     ExchangeType.Topic,
            durable:  true);

        // ── PaymentSucceeded queue ────────────────────────────────────────────
        channel.QueueDeclare(SucceededQueue, durable: true,
            exclusive: false, autoDelete: false);
        channel.QueueBind(SucceededQueue, ExchangeName, "PaymentSucceeded");

        // ── PaymentFailed queue ───────────────────────────────────────────────
        channel.QueueDeclare(FailedQueue, durable: true,
            exclusive: false, autoDelete: false);
        channel.QueueBind(FailedQueue, ExchangeName, "PaymentFailed");

        channel.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

        // ── Consumer for PaymentSucceeded ─────────────────────────────────────
        var succeededConsumer = new AsyncEventingBasicConsumer(channel);
        succeededConsumer.Received += async (_, args) =>
        {
            try
            {
                var body  = Encoding.UTF8.GetString(args.Body.ToArray());
                var e     = JsonSerializer.Deserialize<PaymentSucceededEvent>(body,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

                var email = _templates.PaymentSucceeded(e);
                await _emailService.SendAsync(email);

                channel.BasicAck(args.DeliveryTag, false);
                _logger.LogInformation(
                    "Payment success email sent. PaymentId: {Id}", e.PaymentId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process PaymentSucceeded event.");
                channel.BasicNack(args.DeliveryTag, false, true);
            }
        };

        // ── Consumer for PaymentFailed ────────────────────────────────────────
        var failedConsumer = new AsyncEventingBasicConsumer(channel);
        failedConsumer.Received += async (_, args) =>
        {
            try
            {
                var body  = Encoding.UTF8.GetString(args.Body.ToArray());
                var e     = JsonSerializer.Deserialize<PaymentFailedEvent>(body,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

                var email = _templates.PaymentFailed(e);
                await _emailService.SendAsync(email);

                channel.BasicAck(args.DeliveryTag, false);
                _logger.LogInformation(
                    "Payment failure email sent. PaymentId: {Id}", e.PaymentId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process PaymentFailed event.");
                channel.BasicNack(args.DeliveryTag, false, true);
            }
        };

        // Start consuming both queues
        channel.BasicConsume(SucceededQueue, autoAck: false, succeededConsumer);
        channel.BasicConsume(FailedQueue,    autoAck: false, failedConsumer);

        _logger.LogInformation(
            "PaymentConsumer started. Listening on: {S}, {F}",
            SucceededQueue, FailedQueue);

        return Task.CompletedTask;
    }
}
