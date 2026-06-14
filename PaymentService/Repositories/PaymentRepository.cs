using Microsoft.EntityFrameworkCore;
using PaymentService.Data;
using PaymentService.Models;

namespace PaymentService.Repositories;

public interface IPaymentRepository
{
    Task<Payment?>      GetByIdAsync(int id);
    Task<Payment?>      GetByOrderIdAsync(int orderId);
    Task<List<Payment>> GetByUserIdAsync(string userId);
    Task<List<Payment>> GetAllAsync(int page, int pageSize);
    Task<Payment>       CreateAsync(Payment payment);
    Task<Payment>       UpdateAsync(Payment payment);
}

public class PaymentRepository : IPaymentRepository
{
    private readonly AppDbContext _db;
    public PaymentRepository(AppDbContext db) => _db = db;

    public async Task<Payment?> GetByIdAsync(int id) =>
        await _db.Payments.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);

    public async Task<Payment?> GetByOrderIdAsync(int orderId) =>
        await _db.Payments.AsNoTracking()
                          .FirstOrDefaultAsync(p => p.OrderId == orderId);

    public async Task<List<Payment>> GetByUserIdAsync(string userId) =>
        await _db.Payments.AsNoTracking()
                          .Where(p => p.UserId == userId)
                          .OrderByDescending(p => p.CreatedAt)
                          .ToListAsync();

    public async Task<List<Payment>> GetAllAsync(int page, int pageSize) =>
        await _db.Payments.AsNoTracking()
                          .OrderByDescending(p => p.CreatedAt)
                          .Skip((page - 1) * pageSize)
                          .Take(pageSize)
                          .ToListAsync();

    public async Task<Payment> CreateAsync(Payment payment)
    {
        payment.CreatedAt = DateTime.UtcNow;
        payment.UpdatedAt = DateTime.UtcNow;
        _db.Payments.Add(payment);
        await _db.SaveChangesAsync();
        return payment;
    }

    public async Task<Payment> UpdateAsync(Payment payment)
    {
        payment.UpdatedAt = DateTime.UtcNow;
        _db.Payments.Update(payment);
        await _db.SaveChangesAsync();
        return payment;
    }
}
