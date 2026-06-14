using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using OrderService.Repositories;

namespace OrderService.BackgroundServices;

public class OutboxProcessor : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration       _config;
    private readonly ILogger<OutboxProcessor> _logger;
    private readonly TimeSpan _interval = TimeSpan.FromSeconds(5);
    private const string ExchangeName = "smartcart";

    public OutboxProcessor(IServiceScopeFactory scopeFactory, IConfiguration config, ILogger<OutboxProcessor> logger)
    {
        _scopeFactory = scopeFactory;
        _config       = config;
        _logger       = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("OutboxProcessor started — polling every 5 seconds.");
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await ProcessOutboxEventsAsync(); }
            catch (Exception ex) { _logger.LogError(ex, "OutboxProcessor error."); }
            await Task.Delay(_interval, stoppingToken);
        }
    }

    private async Task ProcessOutboxEventsAsync()
    {
        using var scope  = _scopeFactory.CreateScope();
        var outboxRepo   = scope.ServiceProvider.GetRequiredService<IOutboxRepository>();
        var unprocessed  = await outboxRepo.GetUnprocessedAsync(batchSize: 10);
        if (!unprocessed.Any()) return;

        _logger.LogInformation("OutboxProcessor: {Count} events found.", unprocessed.Count);

        IConnection? connection = null;
        IModel? channel = null;
        try
        {
            var factory = new ConnectionFactory
            {
                HostName = _config["RabbitMQ:Host"] ?? "localhost",
                Port     = int.Parse(_config["RabbitMQ:Port"] ?? "5672"),
                UserName = _config["RabbitMQ:Username"] ?? "guest",
                Password = _config["RabbitMQ:Password"] ?? "guest",
                DispatchConsumersAsync = true
            };
            connection = factory.CreateConnection("SmartCart.OutboxProcessor");
            channel    = connection.CreateModel();
            channel.ExchangeDeclare(ExchangeName, ExchangeType.Topic, durable: true);

            foreach (var outboxEvent in unprocessed)
            {
                try
                {
                    var body       = Encoding.UTF8.GetBytes(outboxEvent.Payload);
                    var properties = channel.CreateBasicProperties();
                    properties.Persistent  = true;
                    properties.ContentType = "application/json";
                    properties.MessageId   = outboxEvent.Id.ToString();

                    channel.BasicPublish(ExchangeName, outboxEvent.EventType, properties, body);
                    await outboxRepo.MarkProcessedAsync(outboxEvent.Id);
                    _logger.LogInformation("Published: {EventType} | OutboxId: {Id}", outboxEvent.EventType, outboxEvent.Id);
                }
                catch (Exception ex)
                {
                    await outboxRepo.MarkFailedAsync(outboxEvent.Id, ex.Message);
                    _logger.LogError(ex, "Failed to publish OutboxEvent {Id}.", outboxEvent.Id);
                }
            }
        }
        finally
        {
            channel?.Close(); channel?.Dispose();
            connection?.Close(); connection?.Dispose();
        }
    }
}
