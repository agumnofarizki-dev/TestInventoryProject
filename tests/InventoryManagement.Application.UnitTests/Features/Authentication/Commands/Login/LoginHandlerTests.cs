using InventoryManagement.Application.Common.Authentication;
using InventoryManagement.Application.Features.Authentication.Login;
using Microsoft.Extensions.Logging;

namespace InventoryManagement.Application.UnitTests.Features.Authentication.Commands.Login;

public sealed class LoginHandlerTests
{
    private readonly IIdentityService    _identity    = Substitute.For<IIdentityService>();
    private readonly ITokenService       _tokenService = Substitute.For<ITokenService>();
    private readonly IApplicationDbContext _context   = Substitute.For<IApplicationDbContext>();
    private readonly IDateTime           _dateTime    = Substitute.For<IDateTime>();
    private readonly ILogger<LoginHandler> _logger = Substitute.For<ILogger<LoginHandler>>();

    private LoginHandler CreateHandler() =>
        new(_identity, _tokenService, _context, _dateTime, _logger);

    private static LoginCommand ValidCommand() =>
        new("testuser", "Password123!", null, "127.0.0.1", "TestAgent");

    [Fact]
    public async Task Handle_UserNotFound_ReturnsInvalidCredentials()
    {
        // Arrange
        _identity.FindUserAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((ApplicationUser?)null);

        // Act
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
    }

    [Fact]
    public async Task Handle_InactiveUser_ReturnsInvalidCredentials()
    {
        // Arrange
        var user = CreateActiveUser();
        // Deactivated users have IsActive = false; we'll use reflection to set it
        SetIsActive(user, false);
        _identity.FindUserAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(user);

        // Act
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
    }

    [Fact]
    public async Task Handle_LockedOutUser_ReturnsAccountLocked()
    {
        // Arrange
        var user = CreateActiveUser();
        _identity.FindUserAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(user);
        _identity.IsLockedOutAsync(user).Returns(true);

        // Act
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.AccountLocked");
    }

    [Fact]
    public async Task Handle_WrongPassword_ReturnsInvalidCredentials()
    {
        // Arrange
        var user = CreateActiveUser();
        _identity.FindUserAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(user);
        _identity.IsLockedOutAsync(user).Returns(false);
        _identity.CheckPasswordAsync(user, Arg.Any<string>()).Returns(false);

        // Act
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
    }

    [Fact]
    public async Task Handle_ValidCredentials_ReturnsLoginResponse()
    {
        // Arrange
        var now  = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var user = CreateActiveUser();
        var roles = new List<string> { "Staff" };

        _identity.FindUserAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(user);
        _identity.IsLockedOutAsync(user).Returns(false);
        _identity.CheckPasswordAsync(user, Arg.Any<string>()).Returns(true);
        _identity.GetRolesAsync(user).Returns(roles.AsReadOnly());
        _dateTime.UtcNow.Returns(now);
        var authResult = new AuthenticationResult(
            AccessToken:           "access-token-value",
            RefreshToken:          "refresh-token-value",
            TokenType:             "Bearer",
            ExpiresAt:             now.AddHours(1),
            RefreshTokenExpiresAt: now.AddDays(7),
            User:                  new AuthenticatedUser(user.Id, user.UserName ?? string.Empty, user.Email ?? string.Empty, user.FullName, roles));
        _tokenService.AuthenticateAsync(Arg.Any<AuthenticatedUser>(), Arg.Any<CancellationToken>())
            .Returns(authResult);
        _context.RefreshTokens.Add(Arg.Any<InventoryManagement.Domain.Entities.RefreshToken>());
        _context.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        // Act
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("access-token-value");
        result.Value.Roles.Should().ContainSingle("Staff");
        result.Value.UserId.Should().Be(user.Id);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static ApplicationUser CreateActiveUser()
    {
        var user = new ApplicationUser(
            "Test",
            "User",
            "testuser@example.com",
            null,
            DateTime.UtcNow);

        // UserName is set in constructor from email; we need it to match a lookup
        user.UserName = "testuser";
        return user;
    }

    private static void SetIsActive(ApplicationUser user, bool value)
    {
        // IsActive has a private setter — use reflection for test purposes only.
        var prop = typeof(ApplicationUser)
            .GetProperty(nameof(ApplicationUser.IsActive),
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        prop?.SetValue(user, value);
    }
}
