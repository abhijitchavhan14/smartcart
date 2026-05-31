using Microsoft.EntityFrameworkCore;
using UserService.Data;
using UserService.Models;

namespace UserService.Repositories;

// ── Interface ──────────────────────────────────────────────────────────────
public interface IUserRepository
{
    Task<User?> GetByEmailAsync(string email);
    Task<User?> GetByIdAsync(int id);
    Task<bool> EmailExistsAsync(string email);
    Task<User> CreateAsync(User user);
}

// ── Implementation ─────────────────────────────────────────────────────────
public class UserRepository : IUserRepository
{
    private readonly AppDbContext _db;

    public UserRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task<User?> GetByEmailAsync(string email)
    {
        // Uses IX_Users_Email index — fast O(log n) lookup
        return await _db.Users
                        .AsNoTracking()
                        .FirstOrDefaultAsync(u => u.Email == email.ToLower()
                                               && u.IsActive);
    }

    public async Task<User?> GetByIdAsync(int id)
    {
        return await _db.Users
                        .AsNoTracking()
                        .FirstOrDefaultAsync(u => u.Id == id && u.IsActive);
    }

    public async Task<bool> EmailExistsAsync(string email)
    {
        return await _db.Users
                        .AnyAsync(u => u.Email == email.ToLower());
    }

    public async Task<User> CreateAsync(User user)
    {
        user.Email = user.Email.ToLower().Trim();
        user.CreatedAt = DateTime.UtcNow;

        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return user;
    }
}
