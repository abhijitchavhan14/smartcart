using PaymentService.Models;
using PaymentService.Repositories;
using PaymentService.Saga;

namespace PaymentService.Services;

public interface IPaymentService
{
    Task<PaymentResponse>       ProcessPaymentAsync(PaymentRequest request, string userId, string userEmail);
    Task<PaymentResponse?>      GetPaymentAsync(int id);
    Task<PaymentResponse?>      GetByOrderIdAsync(int orderId);
    Task<List<PaymentResponse>> GetMyPaymentsAsync(string userId);
    Task<List<PaymentResponse>> GetAllPaymentsAsync(int page, int pageSize);
    Task<PaymentResponse?>      RefundAsync(int id, RefundRequest request);
}

public class PaymentService : IPaymentService
{
    private readonly IPaymentRepository _repo;
    private readonly IPaymentSaga       _saga;
    private readonly ILogger<PaymentService> _logger;

    public PaymentService(
        IPaymentRepository repo,
        IPaymentSaga saga,
        ILogger<PaymentService> logger)
    {
        _repo   = repo;
        _saga   = saga;
        _logger = logger;
    }

    // ── Process Payment — delegates to Saga ──────────────────────────────
    public async Task<PaymentResponse> ProcessPaymentAsync(
        PaymentRequest request, string userId, string userEmail)
    {
        // Check duplicate — one payment per order
        var existing = await _repo.GetByOrderIdAsync(request.OrderId);
        if (existing != null && existing.Status == PaymentStatus.Succeeded)
            throw new InvalidOperationException(
                $"Order {request.OrderId} is already paid.");

        var payment = await _saga.ExecuteAsync(request, userId, userEmail);
        return MapToResponse(payment);
    }

    public async Task<PaymentResponse?> GetPaymentAsync(int id)
    {
        var payment = await _repo.GetByIdAsync(id);
        return payment == null ? null : MapToResponse(payment);
    }

    public async Task<PaymentResponse?> GetByOrderIdAsync(int orderId)
    {
        var payment = await _repo.GetByOrderIdAsync(orderId);
        return payment == null ? null : MapToResponse(payment);
    }

    public async Task<List<PaymentResponse>> GetMyPaymentsAsync(string userId)
    {
        var payments = await _repo.GetByUserIdAsync(userId);
        return payments.Select(MapToResponse).ToList();
    }

    public async Task<List<PaymentResponse>> GetAllPaymentsAsync(int page, int pageSize)
    {
        var payments = await _repo.GetAllAsync(page, pageSize);
        return payments.Select(MapToResponse).ToList();
    }

    // ── Refund ────────────────────────────────────────────────────────────
    public async Task<PaymentResponse?> RefundAsync(int id, RefundRequest request)
    {
        var payment = await _repo.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Payment {id} not found.");

        if (payment.Status != PaymentStatus.Succeeded)
            throw new InvalidOperationException("Only succeeded payments can be refunded.");

        payment.Status = PaymentStatus.Refunded;
        var updated    = await _repo.UpdateAsync(payment);

        _logger.LogInformation(
            "Payment refunded. PaymentId: {Id}, Amount: {Amount}",
            id, request.Amount);

        return MapToResponse(updated);
    }

    private static PaymentResponse MapToResponse(Payment p) => new()
    {
        Id            = p.Id,
        OrderId       = p.OrderId,
        UserId        = p.UserId,
        Amount        = p.Amount,
        Status        = p.Status.ToString(),
        Method        = p.Method.ToString(),
        TransactionId = p.TransactionId,
        FailureReason = p.FailureReason,
        CreatedAt     = p.CreatedAt,
        UpdatedAt     = p.UpdatedAt
    };
}
