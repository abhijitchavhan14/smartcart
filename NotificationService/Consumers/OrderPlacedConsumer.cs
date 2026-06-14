using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using NotificationService.Models;
using NotificationService.Services;

namespace NotificationService.Consumers;

/// <summary>
/// Listens to "order.placed" queue on RabbitMQ.
/// Sends confirmation email when an order is placed.
/// Fully decoupled from OrderService — doesn't know it exists.
/// </summary>
public class OrderPlacedConsumer : BackgroundService
{
    private readonly IRabbitMQConnection     _rabbitMQ;
    private readonly IEmailService           _emailService;
    private readonly IEmailTemplateService   _templates;
    private readonly ILogger<OrderPlacedConsumer> _logger;

    private const string ExchangeName = "smartcart";
    private const string QueueName    = "notification.order.placed";
    private const string RoutingKey   = "OrderPlaced";

    public OrderPlacedConsumer(
        IRabbitMQConnection rabbitMQ,
        IEmailService emailService,
        IEmailTemplateService templates,
        ILogger<OrderPlacedConsumer> logger)
    {
        _rabbitMQ     = rabbitMQ;
        _emailService = emailService;
        _templates    = templates;
        _logger       = logger;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var channel = _rabbitMQ.CreateChannel();

        // ── Declare exchange + queue + binding ───────────────────────────────
        // Idempotent — safe to call even if already exists
        channel.ExchangeDeclare(
            exchange: ExchangeName,
            type:     ExchangeType.Topic,
            durable:  true);

        channel.QueueDeclare(
            queue:      QueueName,
            durable:    true,   // survives broker restart
            exclusive:  false,
            autoDelete: false);

        channel.QueueBind(
            queue:      QueueName,
            exchange:   ExchangeName,
            routingKey: RoutingKey);

        // Process one message at a time — don't overwhelm email server
        channel.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

        var consumer = new AsyncEventingBasicConsumer(channel);

        consumer.Received += async (_, eventArgs) =>
        {
            var body    = eventArgs.Body.ToArray();
            var message = Encoding.UTF8.GetString(body);

            try
            {
                _logger.LogInformation(
                    "OrderPlacedConsumer received message. DeliveryTag: {Tag}",
                    eventArgs.DeliveryTag);

                var orderEvent = JsonSerializer.Deserialize<OrderPlacedEvent>(
                    message,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (orderEvent == null)
                    throw new InvalidOperationException("Failed to deserialize OrderPlacedEvent.");

                // Build and send confirmation email
                var email = _templates.OrderPlaced(orderEvent);
                await _emailService.SendAsync(email);

                // Acknowledge — remove from queue
                channel.BasicAck(eventArgs.DeliveryTag, multiple: false);

                _logger.LogInformation(
                    "Order confirmation email sent. OrderId: {OrderId}, Email: {Email}",
                    orderEvent.OrderId, orderEvent.UserEmail);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Failed to process OrderPlaced event. DeliveryTag: {Tag}",
                    eventArgs.DeliveryTag);

                // Negative acknowledge — requeue for retry
                channel.BasicNack(
                    eventArgs.DeliveryTag,
                    multiple: false,
                    requeue:  true);
            }
        };

        channel.BasicConsume(
            queue:       QueueName,
            autoAck:     false, // manual ack — we control when message is removed
            consumer:    consumer);

        _logger.LogInformation(
            "OrderPlacedConsumer started. Listening on queue: {Queue}", QueueName);

        return Task.CompletedTask;
    }
}
