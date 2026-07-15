using InventoryManagement.Domain.Entities;
using InventoryManagement.Infrastructure.Seeding;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;

namespace InventoryManagement.Application.UnitTests.Seeding;

/// <summary>
/// Tests for <see cref="RoleSeeder"/>.
///
/// <para>
/// <see cref="RoleManager{TRole}"/> is mocked via NSubstitute using the standard
/// constructor-injection pattern for Identity test doubles.
/// </para>
/// </summary>
public sealed class RoleSeederTests
{
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly RoleSeeder _sut;

    public RoleSeederTests()
    {
        _roleManager = Substitute.For<RoleManager<ApplicationRole>>(
            Substitute.For<IRoleStore<ApplicationRole>>(),
            null, null, null, null);

        _sut = new RoleSeeder(_roleManager, NullLogger<RoleSeeder>.Instance);
    }

    [Fact]
    public async Task SeedAsync_WhenNoRolesExist_CreatesAllFourRoles()
    {
        // Arrange — no role exists
        _roleManager.RoleExistsAsync(Arg.Any<string>()).Returns(false);
        _roleManager.CreateAsync(Arg.Any<ApplicationRole>())
            .Returns(IdentityResult.Success);

        // Act
        await _sut.SeedAsync();

        // Assert — CreateAsync called once per application role
        await _roleManager.Received(RoleSeeder.ApplicationRoles.Count)
            .CreateAsync(Arg.Any<ApplicationRole>());
    }

    [Fact]
    public async Task SeedAsync_WhenAllRolesExist_DoesNotCallCreateAsync()
    {
        // Arrange — every role already exists
        _roleManager.RoleExistsAsync(Arg.Any<string>()).Returns(true);

        // Act
        await _sut.SeedAsync();

        // Assert
        await _roleManager.DidNotReceive().CreateAsync(Arg.Any<ApplicationRole>());
    }

    [Fact]
    public async Task SeedAsync_WhenSomeRolesExist_CreatesOnlyMissingRoles()
    {
        // Arrange — only "Admin" does not exist
        _roleManager.RoleExistsAsync("Admin").Returns(false);
        _roleManager.RoleExistsAsync(Arg.Is<string>(r => r != "Admin")).Returns(true);
        _roleManager.CreateAsync(Arg.Any<ApplicationRole>())
            .Returns(IdentityResult.Success);

        // Act
        await _sut.SeedAsync();

        // Assert — only 1 role created
        await _roleManager.Received(1).CreateAsync(Arg.Any<ApplicationRole>());
    }

    [Fact]
    public async Task SeedAsync_IsIdempotent_RunningTwiceWithAllExistingRoles()
    {
        // Simulate second run where all roles exist
        _roleManager.RoleExistsAsync(Arg.Any<string>()).Returns(true);

        await _sut.SeedAsync();
        await _sut.SeedAsync();

        await _roleManager.DidNotReceive().CreateAsync(Arg.Any<ApplicationRole>());
    }

    [Fact]
    public void Order_IsOne()
    {
        _sut.Order.Should().Be(1);
    }

    [Fact]
    public void ApplicationRoles_ContainsExpectedRoleNames()
    {
        RoleSeeder.ApplicationRoles.Should().BeEquivalentTo(
            new[] { "Admin", "WarehouseManager", "WarehouseStaff", "Viewer" });
    }
}
