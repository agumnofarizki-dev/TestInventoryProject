using InventoryManagement.Domain.Entities;
using InventoryManagement.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace InventoryManagement.Application.UnitTests.Seeding;

/// <summary>
/// Tests for <see cref="CategorySeeder"/>.
/// </summary>
public sealed class CategorySeederTests
{
    private static DbSet<ApplicationUser> BuildAdminUsersDbSet()
    {
        var admin = new ApplicationUser("Admin", "System", UserSeeder.AdminEmail, null, DateTime.UtcNow)
        {
            Id       = CategorySeeder.SeedActorId,
            UserName = UserSeeder.AdminUserName,
        };
        return DbSetMockHelper.Create(new List<ApplicationUser> { admin });
    }

    private static CategorySeeder CreateSeeder(List<Category> existingCategories)
    {
        var context    = Substitute.For<IApplicationDbContext>();
        var dbSet      = DbSetMockHelper.Create(existingCategories);
        var usersDbSet = BuildAdminUsersDbSet();
        context.Categories.Returns(dbSet);
        context.Users.Returns(usersDbSet);
        context.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        return new CategorySeeder(context, NullLogger<CategorySeeder>.Instance);
    }

    [Fact]
    public async Task SeedAsync_WhenNoCategories_AddsAllFiveCategories()
    {
        var existingCategories = new List<Category>();
        var context    = Substitute.For<IApplicationDbContext>();
        var dbSet      = DbSetMockHelper.Create(existingCategories);
        var usersDbSet = BuildAdminUsersDbSet();
        context.Categories.Returns(dbSet);
        context.Users.Returns(usersDbSet);
        context.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var sut = new CategorySeeder(context, NullLogger<CategorySeeder>.Instance);

        await sut.SeedAsync();

        dbSet.Received(5).Add(Arg.Any<Category>());
        await context.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SeedAsync_WhenAllCategoriesExist_AddsNone()
    {
        // Pre-populate with all seed categories.
        var now      = DateTime.UtcNow;
        var actor    = CategorySeeder.SeedActorId;
        var existing = new List<Category>
        {
            new("Electronics",    null, actor, now),
            new("Office Supplies", null, actor, now),
            new("Networking",      null, actor, now),
            new("Accessories",     null, actor, now),
            new("Furniture",       null, actor, now),
        };

        var context    = Substitute.For<IApplicationDbContext>();
        var dbSet      = DbSetMockHelper.Create(existing);
        var usersDbSet = BuildAdminUsersDbSet();
        context.Categories.Returns(dbSet);
        context.Users.Returns(usersDbSet);

        var sut = new CategorySeeder(context, NullLogger<CategorySeeder>.Instance);

        await sut.SeedAsync();

        dbSet.DidNotReceive().Add(Arg.Any<Category>());
        await context.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SeedAsync_WhenSomeCategoriesExist_AddsOnlyMissing()
    {
        var now     = DateTime.UtcNow;
        var actor   = CategorySeeder.SeedActorId;
        // Only "Electronics" and "Networking" exist
        var existing = new List<Category>
        {
            new("Electronics", null, actor, now),
            new("Networking",  null, actor, now),
        };

        var context    = Substitute.For<IApplicationDbContext>();
        var dbSet      = DbSetMockHelper.Create(existing);
        var usersDbSet = BuildAdminUsersDbSet();
        context.Categories.Returns(dbSet);
        context.Users.Returns(usersDbSet);
        context.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var sut = new CategorySeeder(context, NullLogger<CategorySeeder>.Instance);

        await sut.SeedAsync();

        // 3 missing categories should be added
        dbSet.Received(3).Add(Arg.Any<Category>());
    }

    [Fact]
    public async Task SeedAsync_IsIdempotent_RunningTwiceAddsEachCategoryOnce()
    {
        var context    = Substitute.For<IApplicationDbContext>();
        var usersDbSet = BuildAdminUsersDbSet();
        context.Users.Returns(usersDbSet);

        // First run — empty list
        var emptyList  = new List<Category>();
        var emptyDbSet = DbSetMockHelper.Create(emptyList);
        context.Categories.Returns(emptyDbSet);
        context.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        var sut = new CategorySeeder(context, NullLogger<CategorySeeder>.Instance);
        await sut.SeedAsync();
        emptyDbSet.Received(5).Add(Arg.Any<Category>());

        // Second run — simulate all categories now exist
        var now      = DateTime.UtcNow;
        var actor    = CategorySeeder.SeedActorId;
        var fullList = new List<Category>
        {
            new("Electronics",    null, actor, now),
            new("Office Supplies", null, actor, now),
            new("Networking",      null, actor, now),
            new("Accessories",     null, actor, now),
            new("Furniture",       null, actor, now),
        };
        var fullDbSet = DbSetMockHelper.Create(fullList);
        context.Categories.Returns(fullDbSet);
        await sut.SeedAsync();

        // No additional Add calls on the second run's DbSet
        fullDbSet.DidNotReceive().Add(Arg.Any<Category>());
    }

    [Fact]
    public void Order_IsThree()
    {
        var sut = CreateSeeder(new List<Category>());
        sut.Order.Should().Be(3);
    }

    [Fact]
    public void SeedActorId_IsConsistentAcrossInstances()
    {
        CategorySeeder.SeedActorId.Should().NotBe(Guid.Empty);
        CategorySeeder.SeedActorId.Should().Be(CategorySeeder.SeedActorId);
    }
}
