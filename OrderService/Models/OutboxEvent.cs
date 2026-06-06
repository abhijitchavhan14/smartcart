namespace OrderService.Models;

public class OutboxEvent
{
    public int Id { get; set; }
    public string EventType { get; set; } = string.Empty; // "OrderPlaced", "OrderCancelled"
    public string Payload { get; set; } = string.Empty;   // JSON serialized event
    public bool IsProcessed { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }
    public int RetryCount { get; set; } = 0;
    public string? Error { get; set; }
}
