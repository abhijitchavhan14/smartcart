using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PaymentService.Models;
using PaymentService.Services;

namespace PaymentService.Controllers;

[ApiController]
[Route("api/v1/payments")]
[Produces("application/json")]
public class PaymentController : ControllerBase
{
    private readonly IPaymentService _paymentService;
    private readonly ILogger<PaymentController> _logger;

    public PaymentController(IPaymentService paymentService, ILogger<PaymentController> logger)
    {
        _paymentService = paymentService;
        _logger         = logger;
    }

    // ── POST /api/v1/payments ───────────────────────────────────────────────
    /// <summary>Process payment for an order</summary>
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> ProcessPayment([FromBody] PaymentRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse<object>.Fail(GetModelErrors()));

        try
        {
            var payment = await _paymentService.ProcessPaymentAsync(
                request, GetUserId(), GetUserEmail());

            return Ok(ApiResponse<PaymentResponse>.Ok(payment,
                "Payment processed successfully."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    // ── GET /api/v1/payments/{id} ───────────────────────────────────────────
    /// <summary>Get payment by ID</summary>
    [HttpGet("{id:int}")]
    [Authorize]
    public async Task<IActionResult> GetPayment(int id)
    {
        var payment = await _paymentService.GetPaymentAsync(id);
        if (payment == null)
            return NotFound(ApiResponse<object>.Fail($"Payment {id} not found."));

        // Users can only see their own payments
        if (payment.UserId != GetUserId() && !User.IsInRole("Admin"))
            return Forbid();

        return Ok(ApiResponse<PaymentResponse>.Ok(payment));
    }

    // ── GET /api/v1/payments/order/{orderId} ────────────────────────────────
    /// <summary>Get payment by Order ID</summary>
    [HttpGet("order/{orderId:int}")]
    [Authorize]
    public async Task<IActionResult> GetByOrderId(int orderId)
    {
        var payment = await _paymentService.GetByOrderIdAsync(orderId);
        if (payment == null)
            return NotFound(ApiResponse<object>.Fail(
                $"No payment found for order {orderId}."));

        return Ok(ApiResponse<PaymentResponse>.Ok(payment));
    }

    // ── GET /api/v1/payments/my ─────────────────────────────────────────────
    /// <summary>Get my payment history</summary>
    [HttpGet("my")]
    [Authorize]
    public async Task<IActionResult> GetMyPayments()
    {
        var payments = await _paymentService.GetMyPaymentsAsync(GetUserId());
        return Ok(ApiResponse<List<PaymentResponse>>.Ok(payments));
    }

    // ── GET /api/v1/payments/admin/all ──────────────────────────────────────
    /// <summary>Get all payments — Admin only</summary>
    [HttpGet("admin/all")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAllPayments(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var payments = await _paymentService.GetAllPaymentsAsync(page, pageSize);
        return Ok(ApiResponse<List<PaymentResponse>>.Ok(payments));
    }

    // ── POST /api/v1/payments/{id}/refund ───────────────────────────────────
    /// <summary>Refund a payment — Admin only</summary>
    [HttpPost("{id:int}/refund")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Refund(int id, [FromBody] RefundRequest request)
    {
        try
        {
            var payment = await _paymentService.RefundAsync(id, request);
            return Ok(ApiResponse<PaymentResponse>.Ok(payment!, "Refund processed."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    private string GetUserId() =>
        User.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? User.FindFirst("sub")?.Value
        ?? throw new UnauthorizedAccessException("UserId not found.");

    private string GetUserEmail() =>
        User.FindFirst(ClaimTypes.Email)?.Value
        ?? User.FindFirst("email")?.Value
        ?? string.Empty;

    private string GetModelErrors() =>
        string.Join(", ", ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage));
}
