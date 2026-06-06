using System.ComponentModel.DataAnnotations;

namespace OrderService.Models;

// ── Request DTOs ──────────────────────────────────────────────────────────────

public class OrderRequest
{
    [Required]
    [MinLength(1, ErrorMessage = "Order must have at least one item")]
    public List<OrderItemRequest> Items { get; set; } = new();

    [Required(ErrorMessage = "Shipping address is required")]
    public string ShippingAddress { get; set; } = string.Empty;
}

public class OrderItemRequest
{
    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "ProductId must be valid")]
    public int ProductId { get; set; }

    [Required]
    [Range(1, 100, ErrorMessage = "Quantity must be between 1 and 100")]
    public int Quantity { get; set; }
}

public class UpdateOrderStatusRequest
{
    [Required]
    public OrderStatus Status { get; set; }
}

// ── Response DTOs ─────────────────────────────────────────────────────────────

public class OrderResponse
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string UserEmail { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public string ShippingAddress { get; set; } = string.Empty;
    public List<OrderItemResponse> Items { get; set; } = new();
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class OrderItemResponse
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductSKU { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalPrice { get; set; }
}

// ── Outbox Events (published to RabbitMQ) ────────────────────────────────────

public record OrderPlacedEvent(
    int OrderId,
    string UserId,
    string UserEmail,
    decimal TotalAmount,
    List<OrderItemResponse> Items,
    DateTime PlacedAt
);

public record OrderCancelledEvent(
    int OrderId,
    string UserId,
    string Reason,
    DateTime CancelledAt
);

// ── Shared ────────────────────────────────────────────────────────────────────

public class ApiResponse<T>
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public T? Data { get; set; }

    public static ApiResponse<T> Ok(T data, string message = "Success") =>
        new() { Success = true, Message = message, Data = data };

    public static ApiResponse<T> Fail(string message) =>
        new() { Success = false, Message = message };
}
