using System.ComponentModel.DataAnnotations;

namespace PaymentService.Models;

// ── Requests ──────────────────────────────────────────────────────────────────

public class PaymentRequest
{
    [Required]
    [Range(1, int.MaxValue)]
    public int OrderId { get; set; }

    [Required]
    [Range(0.01, 999999.99)]
    public decimal Amount { get; set; }

    [Required]
    public PaymentMethod Method { get; set; }

    // Card details (dummy — no real gateway in this project)
    public CardDetails? Card { get; set; }

    // UPI
    public string? UpiId { get; set; }
}

public class CardDetails
{
    [Required]
    public string CardNumber { get; set; } = string.Empty; // masked — last 4 digits only stored

    [Required]
    public string CardHolderName { get; set; } = string.Empty;

    [Required]
    public string ExpiryMonth { get; set; } = string.Empty;

    [Required]
    public string ExpiryYear { get; set; } = string.Empty;

    [Required]
    public string CVV { get; set; } = string.Empty; // never stored
}

public class RefundRequest
{
    [Required]
    [Range(0.01, 999999.99)]
    public decimal Amount { get; set; }

    [Required]
    public string Reason { get; set; } = string.Empty;
}

// ── Responses ─────────────────────────────────────────────────────────────────

public class PaymentResponse
{
    public int           Id            { get; set; }
    public int           OrderId       { get; set; }
    public string        UserId        { get; set; } = string.Empty;
    public decimal       Amount        { get; set; }
    public string        Status        { get; set; } = string.Empty;
    public string        Method        { get; set; } = string.Empty;
    public string?       TransactionId { get; set; }
    public string?       FailureReason { get; set; }
    public DateTime      CreatedAt     { get; set; }
    public DateTime      UpdatedAt     { get; set; }
}

// ── RabbitMQ Events ───────────────────────────────────────────────────────────

public record PaymentSucceededEvent(
    int      PaymentId,
    int      OrderId,
    string   UserId,
    string   UserEmail,
    decimal  Amount,
    DateTime PaidAt
);

public record PaymentFailedEvent(
    int      PaymentId,
    int      OrderId,
    string   UserId,
    string   UserEmail,
    string   Reason,
    DateTime FailedAt
);

// ── Shared ────────────────────────────────────────────────────────────────────

public class ApiResponse<T>
{
    public bool    Success { get; set; }
    public string  Message { get; set; } = string.Empty;
    public T?      Data    { get; set; }

    public static ApiResponse<T> Ok(T data, string message = "Success") =>
        new() { Success = true, Message = message, Data = data };

    public static ApiResponse<T> Fail(string message) =>
        new() { Success = false, Message = message };
}
