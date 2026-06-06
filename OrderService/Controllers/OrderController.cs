using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrderService.Models;
using OrderService.Services;

namespace OrderService.Controllers;

[ApiController]
[Route("api/v1/orders")]
[Produces("application/json")]
public class OrderController : ControllerBase
{
    private readonly IOrderService _orderService;
    private readonly ILogger<OrderController> _logger;

    public OrderController(IOrderService orderService, ILogger<OrderController> logger)
    {
        _orderService = orderService;
        _logger       = logger;
    }

    // ── POST /api/v1/orders ─────────────────────────────────────────────────
    /// <summary>Place a new order — requires Idempotency-Key header</summary>
    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<OrderResponse>), 201)]
    [ProducesResponseType(typeof(ApiResponse<OrderResponse>), 200)] // duplicate request
    [ProducesResponseType(400)]
    public async Task<IActionResult> PlaceOrder(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromBody] OrderRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<object>.Fail(GetModelErrors()));

        // Idempotency-Key is required — client must generate a UUID per request
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return BadRequest(ApiResponse<object>.Fail(
                "Idempotency-Key header is required. Generate a UUID per request."));

        var userId    = GetUserId();
        var userEmail = GetUserEmail();

        try
        {
            var order = await _orderService.PlaceOrderAsync(
                request, idempotencyKey, userId, userEmail);

            // Check if this was a duplicate request (idempotency)
            // If order already existed → return 200 OK (not 201 Created)
            var isNewOrder = order.CreatedAt > DateTime.UtcNow.AddSeconds(-5);

            if (isNewOrder)
                return CreatedAtAction(
                    nameof(GetOrder),
                    new { id = order.Id },
                    ApiResponse<OrderResponse>.Ok(order, "Order placed successfully."));

            return Ok(ApiResponse<OrderResponse>.Ok(order,
                "Duplicate request — returning existing order."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    // ── GET /api/v1/orders ──────────────────────────────────────────────────
    /// <summary>Get my orders</summary>
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> GetMyOrders()
    {
        var userId = GetUserId();
        var orders = await _orderService.GetMyOrdersAsync(userId);
        return Ok(ApiResponse<List<OrderResponse>>.Ok(orders));
    }

    // ── GET /api/v1/orders/{id} ─────────────────────────────────────────────
    /// <summary>Get order by ID</summary>
    [HttpGet("{id:int}")]
    [Authorize]
    public async Task<IActionResult> GetOrder(int id)
    {
        var userId = GetUserId();
        var isAdmin = User.IsInRole("Admin");

        var order = isAdmin
            ? (await _orderService.GetAllOrdersAsync(1, 1000))
                .FirstOrDefault(o => o.Id == id)
            : await _orderService.GetOrderAsync(id, userId);

        if (order == null)
            return NotFound(ApiResponse<object>.Fail($"Order {id} not found."));

        return Ok(ApiResponse<OrderResponse>.Ok(order));
    }

    // ── GET /api/v1/orders/admin/all ────────────────────────────────────────
    /// <summary>Get all orders — Admin only</summary>
    [HttpGet("admin/all")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAllOrders(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var orders = await _orderService.GetAllOrdersAsync(page, pageSize);
        return Ok(ApiResponse<List<OrderResponse>>.Ok(orders));
    }

    // ── PUT /api/v1/orders/{id}/status ──────────────────────────────────────
    /// <summary>Update order status — Admin only</summary>
    [HttpPut("{id:int}/status")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateStatus(
        int id, [FromBody] UpdateOrderStatusRequest request)
    {
        var order = await _orderService.UpdateStatusAsync(id, request.Status);
        if (order == null)
            return NotFound(ApiResponse<object>.Fail($"Order {id} not found."));

        return Ok(ApiResponse<OrderResponse>.Ok(order, "Status updated."));
    }

    // ── PUT /api/v1/orders/{id}/cancel ──────────────────────────────────────
    /// <summary>Cancel order — Customer cancels their own order</summary>
    [HttpPut("{id:int}/cancel")]
    [Authorize]
    public async Task<IActionResult> CancelOrder(int id)
    {
        var userId = GetUserId();

        try
        {
            var order = await _orderService.CancelOrderAsync(id, userId);
            if (order == null)
                return NotFound(ApiResponse<object>.Fail($"Order {id} not found."));

            return Ok(ApiResponse<OrderResponse>.Ok(order, "Order cancelled."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    // ── Private Helpers ────────────────────────────────────────────────────
    private string GetUserId() =>
        User.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? User.FindFirst("sub")?.Value
        ?? throw new UnauthorizedAccessException("User ID not found in token.");

    private string GetUserEmail() =>
        User.FindFirst(ClaimTypes.Email)?.Value
        ?? User.FindFirst("email")?.Value
        ?? string.Empty;

    private string GetModelErrors() =>
        string.Join(", ", ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage));
}
