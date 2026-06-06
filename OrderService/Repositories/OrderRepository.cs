using Microsoft.EntityFrameworkCore;
using OrderService.Data;
using OrderService.Models;

namespace OrderService.Repositories;

// ── Order Repository Interface ────────────────────────────────────────────────
public interface IOrderRepository
{
    Task<Order?>       GetByIdAsync(int id);
    Task<Order?>       GetByIdempotencyKeyAsync(string key);
    Task<List<Order>>  GetByUserIdAsync(string userId);
    Task<List<Order>>  GetAllAsync(int page, int pageSize);
    Task<int>          GetCountAsync();
    Task<Order>        SaveAsync(Order order);
    Task<Order>        UpdateStatusAsync(int id, OrderStatus status);
}

// ── Outbox Repository Interface ───────────────────────────────────────────────
public interface IOutboxRepository
{
    Task SaveAsync(OutboxEvent outboxEvent);
    Task<List<OutboxEvent>> GetUnprocessedAsync(int batchSize = 10);
    Task MarkProcessedAsync(int id);
    Task MarkFailedAsync(int id, string error);
}

// ── Order Repository ──────────────────────────────────────────────────────────
public class OrderRepository : IOrderRepository
{
    private readonly AppDbContext _db;

    public OrderRepository(AppDbContext db) => _db = db;

    public async Task<Order?> GetByIdAsync(int id) =>
        await _db.Orders
                 .AsNoTracking()
                 .Include(o => o.Items)
                 .FirstOrDefaultAsync(o => o.Id == id);

    // Uses IX_Orders_IdempotencyKey — O(log n) lookup
    public async Task<Order?> GetByIdempotencyKeyAsync(string key) =>
        await _db.Orders
                 .AsNoTracking()
                 .Include(o => o.Items)
                 .FirstOrDefaultAsync(o => o.IdempotencyKey == key);

    // Uses IX_Orders_UserId — fast per-user history
    public async Task<List<Order>> GetByUserIdAsync(string userId) =>
        await _db.Orders
                 .AsNoTracking()
                 .Include(o => o.Items)
                 .Where(o => o.UserId == userId)
                 .OrderByDescending(o => o.CreatedAt)
                 .ToListAsync();

    public async Task<List<Order>> GetAllAsync(int page, int pageSize) =>
        await _db.Orders
                 .AsNoTracking()
                 .Include(o => o.Items)
                 .OrderByDescending(o => o.CreatedAt)
                 .Skip((page - 1) * pageSize)
                 .Take(pageSize)
                 .ToListAsync();

    public async Task<int> GetCountAsync() =>
        await _db.Orders.CountAsync();

    public async Task<Order> SaveAsync(Order order)
    {
        _db.Orders.Add(order);
        // Note: SaveChanges called in OrderService within transaction
        return order;
    }

    public async Task<Order> UpdateStatusAsync(int id, OrderStatus status)
    {
        var order = await _db.Orders.FindAsync(id)
            ?? throw new KeyNotFoundException($"Order {id} not found.");

        order.Status    = status;
        order.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return order;
    }
}

// ── Outbox Repository ─────────────────────────────────────────────────────────
public class OutboxRepository : IOutboxRepository
{
    private readonly AppDbContext _db;

    public OutboxRepository(AppDbContext db) => _db = db;

    public async Task SaveAsync(OutboxEvent outboxEvent)
    {
        _db.OutboxEvents.Add(outboxEvent);
        // Note: SaveChanges called in OrderService within transaction
    }

    // Uses IX_OutboxEvents_IsProcessed_CreatedAt — critical for OutboxProcessor
    public async Task<List<OutboxEvent>> GetUnprocessedAsync(int batchSize = 10) =>
        await _db.OutboxEvents
                 .Where(e => !e.IsProcessed && e.RetryCount < 3)
                 .OrderBy(e => e.CreatedAt)
                 .Take(batchSize)
                 .ToListAsync();

    public async Task MarkProcessedAsync(int id)
    {
        var e = await _db.OutboxEvents.FindAsync(id);
        if (e == null) return;
        e.IsProcessed  = true;
        e.ProcessedAt  = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    public async Task MarkFailedAsync(int id, string error)
    {
        var e = await _db.OutboxEvents.FindAsync(id);
        if (e == null) return;
        e.RetryCount++;
        e.Error = error;
        await _db.SaveChangesAsync();
    }
}
