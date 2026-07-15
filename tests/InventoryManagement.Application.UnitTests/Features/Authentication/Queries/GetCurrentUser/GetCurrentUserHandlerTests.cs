using InventoryManagement.Application.Features.Authentication.GetCurrentUser;

namespace InventoryManagement.Application.UnitTests.Features.Authentication.Queries.GetCurrentUser;

public sealed class GetCurrentUserHandlerTests
{
    private readonly ICurrentUser          _currentUser = Substitute.For<ICurrentUser>();
    private readonly IApplicationDbContext _context     = Substitute.For<IApplicationDbContext>();

    private GetCurrentUserHandler CreateHandler() =>
        new(_currentUser, _context);

    private static ApplicationUser CreateUser(Guid id)
    {
        var user = new ApplicationUser("Jane", "Doe", "jane@example.com", null, DateTime.UtcNow);
        // Override the auto-generated Id so tests can assert the exact value.
        typeof(Microsoft.AspNetCore.Identity.IdentityUser<Guid>)
            .GetProperty(nameof(ApplicationUser.Id))
            ?.SetValue(user, id);
        return user;
    }

    [Fact]
    public async Task Handle_AuthenticatedUser_ReturnsProfile()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var user   = CreateUser(userId);
        var roles  = new List<string> { "Staff" };

        _currentUser.UserId.Returns(userId);
        _currentUser.Roles.Returns(roles.AsReadOnly());

        var usersDbSet = DbSetMockHelper.Create(new List<ApplicationUser> { user });
        _context.Users.Returns(usersDbSet);

        // Act
        var result = await CreateHandler().Handle(new GetCurrentUserQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.UserId.Should().Be(userId);
        result.Value.FullName.Should().Be("Jane Doe");
        result.Value.Email.Should().Be("jane@example.com");
        result.Value.Roles.Should().ContainSingle("Staff");
    }

    [Fact]
    public async Task Handle_UserNotFoundInDb_ReturnsFailure()
    {
        // Arrange — user exists in JWT claims but not in the DB (stale token).
        var userId = Guid.NewGuid();
        _currentUser.UserId.Returns(userId);
        _currentUser.Roles.Returns(Array.Empty<string>().ToList().AsReadOnly());

        var emptyUsersDbSet = DbSetMockHelper.Create(new List<ApplicationUser>());
        _context.Users.Returns(emptyUsersDbSet);

        // Act
        var result = await CreateHandler().Handle(new GetCurrentUserQuery(), CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.InvalidCredentials");
    }

    [Fact]
    public async Task Handle_RolesAreTakenFromCurrentUser_NotDatabase()
    {
        // Arrange — ICurrentUser is the source of truth for roles (JWT claims).
        var userId = Guid.NewGuid();
        var user   = CreateUser(userId);
        var roles  = new List<string> { "Admin", "Manager" };

        _currentUser.UserId.Returns(userId);
        _currentUser.Roles.Returns(roles.AsReadOnly());

        var usersDbSet = DbSetMockHelper.Create(new List<ApplicationUser> { user });
        _context.Users.Returns(usersDbSet);

        // Act
        var result = await CreateHandler().Handle(new GetCurrentUserQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Roles.Should().BeEquivalentTo(new[] { "Admin", "Manager" });
    }
}
