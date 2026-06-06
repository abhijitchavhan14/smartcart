using OrderService.Repositories;

namespace OrderService.BackgroundServices;

/// <summary>
/// Polls OutboxEvents table every 5 seconds and publishes unprocessed events.
/// This is the key piece of the Outbox Pattern — guarantees events are published
/// even if the service crashed after the DB commit but before the publish.
/// </summary>
public class OutboxProcessor : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxProcessor> _logger;
    private readonly TimeSpan _interval = TimeSpan.FromSeconds(5);

    public OutboxProcessor(
        IServiceScopeFactory scopeFactory,
        ILogger<OutboxProcessor> logger)
    {
        _scopeFactory = scopeFactory;
        _logger       = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("OutboxProcessor started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessOutboxEventsAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "OutboxProcessor encountered an error.");
            }

            // Wait before next poll
            await Task.Delay(_interval, stoppingToken);
        }

        _logger.LogInformation("OutboxProcessor stopped.");
    }

    private async Task ProcessOutboxEventsAsync()
    {
        // Use a new scope per execution — DbContext is scoped, BackgroundService is singleton
        using var scope       = _scopeFactory.CreateScope();
        var outboxRepo        = scope.ServiceProvider.GetRequiredService<IOutboxRepository>();

        var unprocessed = await outboxRepo.GetUnprocessedAsync(batchSize: 10);

        if (!unprocessed.Any()) return;

        _logger.LogInformation(
            "OutboxProcessor found {Count} unprocessed events.", unprocessed.Count);

        foreach (var outboxEvent in unprocessed)
        {
            try
            {
                // ── Publish to message broker ──────────────────────────────
                // In Week 5 this will publish to RabbitMQ
                // For now — log the event (simulate publish)
                await PublishEventAsync(outboxEvent.EventType, outboxEvent.Payload);

                // Mark as processed
                await outboxRepo.MarkProcessedAsync(outboxEvent.Id);

                _logger.LogInformation(
                    "OutboxEvent processed. Id: {Id}, Type: {Type}",
                    outboxEvent.Id, outboxEvent.EventType);
            }
            catch (Exception ex)
            {
                // Don't throw — mark as failed and retry on next poll
                await outboxRepo.MarkFailedAsync(outboxEvent.Id, ex.Message);

                _logger.LogError(ex,
                    "Failed to process OutboxEvent {Id}. RetryCount will increment.",
                    outboxEvent.Id);
            }
        }
    }

    private Task PublishEventAsync(string eventType, string payload)
    {
        // ── Week 5: Replace this with RabbitMQ publish ────────────────────
        // var channel = _rabbitMQ.CreateChannel();
        // channel.BasicPublish(exchange: "smartcart", routingKey: eventType, body: payload);

        // For now — simulate with a small delay
        _logger.LogInformation(
            "[SIMULATED PUBLISH] EventType: {EventType} | Payload: {Payload}",
            eventType, payload[..Math.Min(100, payload.Length)] + "...");

        return Task.CompletedTask;
    }
}
