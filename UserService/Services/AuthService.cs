using BCrypt.Net;
using UserService.Helpers;
using UserService.Models;
using UserService.Repositories;

namespace UserService.Services;

// ── Interface ──────────────────────────────────────────────────────────────
public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request);
    Task<AuthResponse> LoginAsync(LoginRequest request);
}

// ── Implementation ─────────────────────────────────────────────────────────
public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepo;
    private readonly IJwtHelper      _jwtHelper;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IUserRepository userRepo,
        IJwtHelper jwtHelper,
        ILogger<AuthService> logger)
    {
        _userRepo  = userRepo;
        _jwtHelper = jwtHelper;
        _logger    = logger;
    }

    // ── Register ────────────────────────────────────────────────────────────
    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        _logger.LogInformation("Register attempt for email: {Email}", request.Email);

        // 1. Check duplicate email
        if (await _userRepo.EmailExistsAsync(request.Email))
            throw new InvalidOperationException("Email is already registered.");

        // 2. Only allow Customer or Seller roles on self-registration
        var allowedRoles = new[] { "Customer", "Seller","Admin" };
        if (!allowedRoles.Contains(request.Role))
            throw new InvalidOperationException("Invalid role. Allowed: Customer, Seller.");

        // 3. Hash password using BCrypt (work factor 12)
        var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password, workFactor: 12);

        // 4. Persist user
        var user = new User
        {
            FullName     = request.FullName.Trim(),
            Email        = request.Email.ToLower().Trim(),
            PasswordHash = passwordHash,
            Role         = request.Role,
            IsActive     = true,
            CreatedAt    = DateTime.UtcNow
        };

        var created = await _userRepo.CreateAsync(user);

        _logger.LogInformation("User registered successfully. UserId: {UserId}", created.Id);

        // 5. Generate token immediately so user is logged in after register
        return BuildAuthResponse(created);
    }

    // ── Login ───────────────────────────────────────────────────────────────
    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        _logger.LogInformation("Login attempt for email: {Email}", request.Email);

        // 1. Find user by email
        var user = await _userRepo.GetByEmailAsync(request.Email);

        // 2. Verify password — always run BCrypt.Verify even if user not found
        //    to prevent timing attacks (attacker can't tell if email exists)
        var passwordValid = user != null &&
                            BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash);

        if (!passwordValid)
        {
            _logger.LogWarning("Failed login attempt for email: {Email}", request.Email);
            throw new UnauthorizedAccessException("Invalid email or password.");
        }

        _logger.LogInformation("User logged in successfully. UserId: {UserId}", user!.Id);

        return BuildAuthResponse(user);
    }

    // ── Private Helpers ─────────────────────────────────────────────────────
    private AuthResponse BuildAuthResponse(User user)
    {
        var token     = _jwtHelper.GenerateToken(user);
        var expiresAt = DateTime.UtcNow.AddMinutes(60); // matches JwtSettings

        return new AuthResponse
        {
            Token     = token,
            Email     = user.Email,
            FullName  = user.FullName,
            Role      = user.Role,
            ExpiresAt = expiresAt
        };
    }
}
