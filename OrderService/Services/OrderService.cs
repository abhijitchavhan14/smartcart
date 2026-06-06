using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrderService.Data;
using OrderService.Models;
using OrderService.Repositories;

namespace OrderService.Services;

// ── Interface ──────────────────────────────────────────────────────────────────
public interface IOrderService
{
    Task<OrderResponse>       PlaceOrderAsync(OrderRequest request, string idempotencyKey, string userId, string userEmail);
    Task<OrderResponse?>      GetOrderAsync(int id, string userId);
    Task<List<OrderResponse>> GetMyOrdersAsync(string userId);
    Task<List<OrderResponse>> GetAllOrdersAsync(int page, int pageSize);
    Task<OrderResponse?>      UpdateStatusAsync(int id, OrderStatus status);
    Task<OrderResponse?>      CancelOrderAsync(int id, string userId);
}

// ── Implementation ─────────────────────────────────────────────────────────────
public class OrderService : IOrderService
{
    private readonly IOrderRepository  _orderRepo;
    private readonly IOutboxRepository _outboxRepo;
    private readonly AppDbContext      _db;
    private readonly ILogger<OrderService> _logger;

    public OrderService(
        IOrderRepository orderRepo,
        IOutboxRepository outboxRepo,
        AppDbContext db,
        ILogger<OrderService> logger)
    {
        _orderRepo  = orderRepo;
        _outboxRepo = outboxRepo;
        _db         = db;
        _logger     = logger;
    }

    // ── Place Order — Idempotency + Outbox Pattern ─────────────────────────
    public async Task<OrderResponse> PlaceOrderAsync(
        OrderRequest request,
        string idempotencyKey,
        string userId,
        string userEmail)
    {
        _logger.LogInformation(
            "PlaceOrder called. UserId: {UserId}, IdempotencyKey: {Key}",
            userId, idempotencyKey);

        // ── Idempotency Check ──────────────────────────────────────────────
        // If this key was already processed → return same result, don't process again
        var existing = await _orderRepo.GetByIdempotencyKeyAsync(idempotencyKey);
        if (existing != null)
        {
            _logger.LogWarning(
                "Duplicate request detected. IdempotencyKey: {Key} already exists.",
                idempotencyKey);
            return MapToResponse(existing);
        }

        // ── Outbox Pattern — atomic DB transaction ─────────────────────────
        // Order + OutboxEvent saved in SAME transaction
        // If service crashes after commit → OutboxProcessor picks up the event
        // If service crashes before commit → nothing saved, safe to retry
        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            // 1. Build order
            var order = new Order
            {
                UserId          = userId,
                UserEmail       = userEmail,
                IdempotencyKey  = idempotencyKey,
                Status          = OrderStatus.Pending,
                ShippingAddress = request.ShippingAddress,
                CreatedAt       = DateTime.UtcNow,
                UpdatedAt       = DateTime.UtcNow,
                Items           = request.Items.Select(i => new OrderItem
                {
                    ProductId   = i.ProductId,
                    ProductName = $"Product {i.ProductId}", // ideally fetch from ProductService
                    ProductSKU  = $"SKU-{i.ProductId}",
                    Quantity    = i.Quantity,
                    UnitPrice   = 0, // ideally fetch from ProductService
                }).ToList()
            };

            // 2. Save order
            await _orderRepo.SaveAsync(order);
            await _db.SaveChangesAsync(); // flush to get order.Id

            // 3. Save outbox event — same transaction
            var outboxEvent = new OutboxEvent
            {
                EventType = "OrderPlaced",
                Payload   = JsonSerializer.Serialize(new OrderPlacedEvent(
                    order.Id,
                    order.UserId,
                    order.UserEmail,
                    order.TotalAmount,
                    order.Items.Select(i => new OrderItemResponse
                    {
                        ProductId   = i.ProductId,
                        ProductName = i.ProductName,
                        ProductSKU  = i.ProductSKU,
                        Quantity    = i.Quantity,
                        UnitPrice   = i.UnitPrice,
                        TotalPrice  = i.TotalPrice,
                    }).ToList(),
                    order.CreatedAt
                )),
                CreatedAt = DateTime.UtcNow
            };

            await _outboxRepo.SaveAsync(outboxEvent);
            await _db.SaveChangesAsync(); // flush outbox event

            // 4. Commit both together — atomically
            await transaction.CommitAsync();

            _logger.LogInformation(
                "Order placed successfully. OrderId: {OrderId}", order.Id);

            return MapToResponse(order);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Failed to place order. Rolling back transaction.");
            throw;
        }
    }

    // ── Get Order ──────────────────────────────────────────────────────────
    public async Task<OrderResponse?> GetOrderAsync(int id, string userId)
    {
        var order = await _orderRepo.GetByIdAsync(id);
        if (order == null) return null;

        // Users can only see their own orders
        if (order.UserId != userId) return null;

        return MapToResponse(order);
    }

    // ── Get My Orders ──────────────────────────────────────────────────────
    public async Task<List<OrderResponse>> GetMyOrdersAsync(string userId)
    {
        var orders = await _orderRepo.GetByUserIdAsync(userId);
        return orders.Select(MapToResponse).ToList();
    }

    // ── Get All Orders (Admin) ─────────────────────────────────────────────
    public async Task<List<OrderResponse>> GetAllOrdersAsync(int page, int pageSize)
    {
        var orders = await _orderRepo.GetAllAsync(page, pageSize);
        return orders.Select(MapToResponse).ToList();
    }

    // ── Update Status (Admin) ──────────────────────────────────────────────
    public async Task<OrderResponse?> UpdateStatusAsync(int id, OrderStatus status)
    {
        var order = await _orderRepo.UpdateStatusAsync(id, status);
        return MapToResponse(order);
    }

    // ── Cancel Order ───────────────────────────────────────────────────────
    public async Task<OrderResponse?> CancelOrderAsync(int id, string userId)
    {
        var order = await _orderRepo.GetByIdAsync(id);
        if (order == null || order.UserId != userId) return null;

        // Can only cancel Pending orders
        if (order.Status != OrderStatus.Pending)
            throw new InvalidOperationException(
                $"Cannot cancel order with status: {order.Status}");

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            // Update status
            order = await _orderRepo.UpdateStatusAsync(id, OrderStatus.Cancelled);

            // Outbox event for cancellation — triggers inventory release
            var outboxEvent = new OutboxEvent
            {
                EventType = "OrderCancelled",
                Payload   = JsonSerializer.Serialize(new OrderCancelledEvent(
                    order.Id,
                    order.UserId,
                    "Cancelled by customer",
                    DateTime.UtcNow
                )),
                CreatedAt = DateTime.UtcNow
            };

            await _outboxRepo.SaveAsync(outboxEvent);
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            return MapToResponse(order);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    // ── Mapper ─────────────────────────────────────────────────────────────
    private static OrderResponse MapToResponse(Order o) => new()
    {
        Id              = o.Id,
        UserId          = o.UserId,
        UserEmail       = o.UserEmail,
        IdempotencyKey  = o.IdempotencyKey,
        Status          = o.Status.ToString(),
        TotalAmount     = o.TotalAmount,
        ShippingAddress = o.ShippingAddress,
        CreatedAt       = o.CreatedAt,
        UpdatedAt       = o.UpdatedAt,
        Items           = o.Items.Select(i => new OrderItemResponse
        {
            ProductId   = i.ProductId,
            ProductName = i.ProductName,
            ProductSKU  = i.ProductSKU,
            Quantity    = i.Quantity,
            UnitPrice   = i.UnitPrice,
            TotalPrice  = i.TotalPrice,
        }).ToList()
    };
}
