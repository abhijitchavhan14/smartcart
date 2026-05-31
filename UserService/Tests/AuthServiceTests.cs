using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using UserService.Helpers;
using UserService.Models;
using UserService.Repositories;
using UserService.Services;

namespace UserService.Tests;

[TestClass]
public class AuthServiceTests
{
    private Mock<IUserRepository> _mockRepo = null!;
    private Mock<IJwtHelper> _mockJwt = null!;
    private Mock<ILogger<AuthService>> _mockLogger = null!;
    private AuthService _authService = null!;

    [TestInitialize]
    public void Setup()
    {
        _mockRepo = new Mock<IUserRepository>();
        _mockJwt = new Mock<IJwtHelper>();
        _mockLogger = new Mock<ILogger<AuthService>>();

        _authService = new AuthService(_mockRepo.Object, _mockJwt.Object, _mockLogger.Object);

        // Default JWT mock — always returns a fake token
        _mockJwt.Setup(j => j.GenerateToken(It.IsAny<User>()))
                .Returns("fake.jwt.token");
    }

    // ── Register Tests ───────────────────────────────────────────────────────

    [TestMethod]
    public async Task Register_ValidRequest_ReturnsAuthResponse()
    {
        // Arrange
        var request = new RegisterRequest
        {
            FullName = "Abhijit Chavhan",
            Email = "abhijit@test.com",
            Password = "Password@123",
            ConfirmPassword = "Password@123",
            Role = "Customer"
        };

        _mockRepo.Setup(r => r.EmailExistsAsync(request.Email)).ReturnsAsync(false);
        _mockRepo.Setup(r => r.CreateAsync(It.IsAny<User>()))
                 .ReturnsAsync((User u) => { u.Id = 1; return u; });

        // Act
        var result = await _authService.RegisterAsync(request);

        // Assert
        Assert.IsNotNull(result);
        Assert.AreEqual("fake.jwt.token", result.Token);
        Assert.AreEqual("Customer", result.Role);
        _mockRepo.Verify(r => r.CreateAsync(It.IsAny<User>()), Times.Once);
    }

    [TestMethod]
    public async Task Register_DuplicateEmail_ThrowsInvalidOperationException()
    {
        // Arrange
        var request = new RegisterRequest
        {
            Email = "existing@test.com",
            Password = "Password@123",
            ConfirmPassword = "Password@123"
        };

        _mockRepo.Setup(r => r.EmailExistsAsync(request.Email)).ReturnsAsync(true);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _authService.RegisterAsync(request));

        Assert.AreEqual("Email is already registered.", ex.Message);
        _mockRepo.Verify(r => r.CreateAsync(It.IsAny<User>()), Times.Never);
    }

    [TestMethod]
    public async Task Register_AdminRole_ThrowsInvalidOperationException()
    {
        // Arrange — users cannot self-register as Admin
        var request = new RegisterRequest
        {
            Email = "hacker@test.com",
            Password = "Password@123",
            ConfirmPassword = "Password@123",
            Role = "Admin" // not allowed
        };

        _mockRepo.Setup(r => r.EmailExistsAsync(request.Email)).ReturnsAsync(false);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _authService.RegisterAsync(request));

        StringAssert.Contains(ex.Message, "Invalid role");
    }

    // ── Login Tests ──────────────────────────────────────────────────────────

    [TestMethod]
    public async Task Login_ValidCredentials_ReturnsAuthResponse()
    {
        // Arrange
        var passwordHash = BCrypt.Net.BCrypt.HashPassword("Password@123");
        var user = new User
        {
            Id = 1,
            Email = "abhijit@test.com",
            FullName = "Abhijit Chavhan",
            PasswordHash = passwordHash,
            Role = "Customer"
        };

        _mockRepo.Setup(r => r.GetByEmailAsync("abhijit@test.com")).ReturnsAsync(user);

        var request = new LoginRequest
        {
            Email = "abhijit@test.com",
            Password = "Password@123"
        };

        // Act
        var result = await _authService.LoginAsync(request);

        // Assert
        Assert.IsNotNull(result);
        Assert.AreEqual("fake.jwt.token", result.Token);
        Assert.AreEqual("abhijit@test.com", result.Email);
    }

    [TestMethod]
    public async Task Login_WrongPassword_ThrowsUnauthorizedException()
    {
        // Arrange
        var passwordHash = BCrypt.Net.BCrypt.HashPassword("CorrectPassword@123");
        var user = new User { Email = "abhijit@test.com", PasswordHash = passwordHash };

        _mockRepo.Setup(r => r.GetByEmailAsync("abhijit@test.com")).ReturnsAsync(user);

        var request = new LoginRequest
        {
            Email = "abhijit@test.com",
            Password = "WrongPassword@123"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _authService.LoginAsync(request));

        Assert.AreEqual("Invalid email or password.", ex.Message);
    }

    [TestMethod]
    public async Task Login_NonExistentEmail_ThrowsUnauthorizedException()
    {
        // Arrange — return null for unknown email
        _mockRepo.Setup(r => r.GetByEmailAsync(It.IsAny<string>()))
                 .ReturnsAsync((User?)null);

        var request = new LoginRequest
        {
            Email = "ghost@test.com",
            Password = "Password@123"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _authService.LoginAsync(request));

        // Should be same message — don't reveal email doesn't exist (security)
        Assert.AreEqual("Invalid email or password.", ex.Message);
    }
}
