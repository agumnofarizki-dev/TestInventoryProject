using InventoryManagement.Domain.Entities;
using InventoryManagement.Infrastructure.Seeding;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;

namespace InventoryManagement.Application.UnitTests.Seeding;

/// <summary>
/// Tests for <see cref="UserSeeder"/>.
/// </summary>
public sealed class UserSeederTests
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly UserSeeder _sut;

    public UserSeederTests()
    {
        _userManager = Substitute.For<UserManager<ApplicationUser>>(
            Substitute.For<IUserStore<ApplicationUser>>(),
            null, null, null, null, null, null, null, null);

        _sut = new UserSeeder(_userManager, NullLogger<UserSeeder>.Instance);
    }

    [Fact]
    public async Task SeedAsync_WhenAdminDoesNotExist_CreatesAdminUser()
    {
        // Arrange
        _userManager.FindByNameAsync(UserSeeder.AdminUserName)
            .Returns((ApplicationUser?)null);
        _userManager.CreateAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>())
            .Returns(IdentityResult.Success);
        _userManager.AddToRoleAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>())
            .Returns(IdentityResult.Success);

        // Act
        await _sut.SeedAsync();

        // Assert
        await _userManager.Received(1)
            .CreateAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
    }

    [Fact]
    public async Task SeedAsync_WhenAdminDoesNotExist_AssignsAdminRole()
    {
        // Arrange
        _userManager.FindByNameAsync(UserSeeder.AdminUserName)
            .Returns((ApplicationUser?)null);
        _userManager.CreateAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>())
            .Returns(IdentityResult.Success);
        _userManager.AddToRoleAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>())
            .Returns(IdentityResult.Success);

        // Act
        await _sut.SeedAsync();

        // Assert — role assigned to "Admin"
        await _userManager.Received(1)
            .AddToRoleAsync(Arg.Any<ApplicationUser>(), "Admin");
    }

    [Fact]
    public async Task SeedAsync_WhenAdminAlreadyExists_DoesNotCallCreateAsync()
    {
        // Arrange — admin user exists
        var existingAdmin = new ApplicationUser(
            "Admin", "System", UserSeeder.AdminEmail, null, DateTime.UtcNow);
        _userManager.FindByNameAsync(UserSeeder.AdminUserName)
            .Returns(existingAdmin);

        // Act
        await _sut.SeedAsync();

        // Assert — no creation attempt
        await _userManager.DidNotReceive()
            .CreateAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
    }

    [Fact]
    public async Task SeedAsync_IsIdempotent_SecondCallSkipsCreation()
    {
        // First call creates the user
        _userManager.FindByNameAsync(UserSeeder.AdminUserName)
            .Returns((ApplicationUser?)null);
        _userManager.CreateAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>())
            .Returns(IdentityResult.Success);
        _userManager.AddToRoleAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>())
            .Returns(IdentityResult.Success);

        await _sut.SeedAsync();

        // Second call — admin now exists
        var created = new ApplicationUser("Admin", "System", UserSeeder.AdminEmail, null, DateTime.UtcNow);
        _userManager.FindByNameAsync(UserSeeder.AdminUserName).Returns(created);

        await _sut.SeedAsync();

        // CreateAsync called exactly once (first run only)
        await _userManager.Received(1)
            .CreateAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
    }

    [Fact]
    public async Task SeedAsync_WhenCreateFails_DoesNotAssignRole()
    {
        // Arrange — create fails
        _userManager.FindByNameAsync(UserSeeder.AdminUserName)
            .Returns((ApplicationUser?)null);
        _userManager.CreateAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>())
            .Returns(IdentityResult.Failed(
                new IdentityError { Code = "PasswordTooWeak", Description = "Password is too weak." }));

        // Act
        await _sut.SeedAsync();

        // Assert — role assignment never attempted
        await _userManager.DidNotReceive()
            .AddToRoleAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
    }

    [Fact]
    public void Order_IsTwo()
    {
        _sut.Order.Should().Be(2);
    }
}
