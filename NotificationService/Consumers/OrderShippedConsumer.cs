using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using NotificationService.Models;
using NotificationService.Services;

namespace NotificationService.Consumers;

/// <summary>
/// Listens to OrderShipped events.
/// Sends shipping notification with tracking number.
/// </summary>
public class OrderShippedConsumer : BackgroundService
{
    private readonly IRabbitMQConnection      _rabbitMQ;
    private readonly IEmailService            _emailService;
    private readonly IEmailTemplateService    _templates;
    private readonly ILogger<OrderShippedConsumer> _logger;

    private const string ExchangeName = "smartcart";
    private const string QueueName    = "notification.order.shipped";

    public OrderShippedConsumer(
        IRabbitMQConnection rabbitMQ,
        IEmailService emailService,
        IEmailTemplateService templates,
        ILogger<OrderShippedConsumer> logger)
    {
        _rabbitMQ     = rabbitMQ;
        _emailService = emailService;
        _templates    = templates;
        _logger       = logger;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var channel = _rabbitMQ.CreateChannel();

        channel.ExchangeDeclare(ExchangeName, ExchangeType.Topic, durable: true);
        channel.QueueDeclare(QueueName, durable: true, exclusive: false, autoDelete: false);
        channel.QueueBind(QueueName, ExchangeName, "OrderShipped");
        channel.BasicQos(0, 1, false);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.Received += async (_, args) =>
        {
            try
            {
                var body  = Encoding.UTF8.GetString(args.Body.ToArray());
                var e     = JsonSerializer.Deserialize<OrderShippedEvent>(body,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

                var email = _templates.OrderShipped(e);
                await _emailService.SendAsync(email);

                channel.BasicAck(args.DeliveryTag, false);
                _logger.LogInformation(
                    "Shipping email sent. OrderId: {Id}, Tracking: {Track}",
                    e.OrderId, e.TrackingNumber);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process OrderShipped event.");
                channel.BasicNack(args.DeliveryTag, false, true);
            }
        };

        channel.BasicConsume(QueueName, autoAck: false, consumer);
        _logger.LogInformation("OrderShippedConsumer started.");
        return Task.CompletedTask;
    }
}
