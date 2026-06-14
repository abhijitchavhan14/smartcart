namespace NotificationService.Models;

// ── Events consumed from RabbitMQ ─────────────────────────────────────────────

public record OrderPlacedEvent(
    int    OrderId,
    string UserId,
    string UserEmail,
    decimal Total,
    string ShippingAddress,
    List<OrderItemEvent> Items,
    DateTime PlacedAt
);

public record OrderItemEvent(
    int    ProductId,
    string ProductName,
    int    Quantity,
    decimal UnitPrice
);

public record PaymentSucceededEvent(
    int    PaymentId,
    int    OrderId,
    string UserId,
    string UserEmail,
    decimal Amount,
    DateTime PaidAt
);

public record PaymentFailedEvent(
    int    PaymentId,
    int    OrderId,
    string UserId,
    string UserEmail,
    string Reason,
    DateTime FailedAt
);

public record OrderShippedEvent(
    int    OrderId,
    string UserId,
    string UserEmail,
    string TrackingNumber,
    string CourierName,
    DateTime ShippedAt
);

public record OrderCancelledEvent(
    int    OrderId,
    string UserId,
    string UserEmail,
    string Reason,
    DateTime CancelledAt
);

// ── Email message model ───────────────────────────────────────────────────────
public class EmailMessage
{
    public string To      { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body    { get; set; } = string.Empty; // HTML body
}

// ── Notification log ──────────────────────────────────────────────────────────
public class NotificationLog
{
    public int      Id          { get; set; }
    public string   EventType   { get; set; } = string.Empty;
    public string   RecipientEmail { get; set; } = string.Empty;
    public string   Subject     { get; set; } = string.Empty;
    public bool     IsSent      { get; set; }
    public string?  Error       { get; set; }
    public DateTime CreatedAt   { get; set; } = DateTime.UtcNow;
}
