using InventoryManagement.Infrastructure.Seeding;
using Microsoft.Extensions.Logging.Abstractions;

namespace InventoryManagement.Application.UnitTests.Seeding;

/// <summary>
/// Tests for <see cref="DatabaseSeeder"/>.
/// Verifies orchestration: seeders execute in <see cref="ISeeder.Order"/> order,
/// and a failing seeder causes the overall seed to propagate the exception.
/// </summary>
public sealed class DatabaseSeederTests
{
    [Fact]
    public async Task SeedAsync_CallsAllSeedersInAscendingOrder()
    {
        var callOrder = new List<int>();

        var seeder1 = Substitute.For<ISeeder>();
        seeder1.Order.Returns(1);
        seeder1.SeedAsync(Arg.Any<CancellationToken>())
            .Returns(call => { callOrder.Add(1); return Task.CompletedTask; });

        var seeder2 = Substitute.For<ISeeder>();
        seeder2.Order.Returns(2);
        seeder2.SeedAsync(Arg.Any<CancellationToken>())
            .Returns(call => { callOrder.Add(2); return Task.CompletedTask; });

        var seeder3 = Substitute.For<ISeeder>();
        seeder3.Order.Returns(3);
        seeder3.SeedAsync(Arg.Any<CancellationToken>())
            .Returns(call => { callOrder.Add(3); return Task.CompletedTask; });

        // Register in reverse order to confirm sorting by Order.
        var sut = new DatabaseSeeder(
            [seeder3, seeder1, seeder2],
            NullLogger<DatabaseSeeder>.Instance);

        await sut.SeedAsync();

        callOrder.Should().ContainInOrder(1, 2, 3);
    }

    [Fact]
    public async Task SeedAsync_CallsEachSeederExactlyOnce()
    {
        var seeder1 = Substitute.For<ISeeder>();
        seeder1.Order.Returns(1);
        seeder1.SeedAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        var seeder2 = Substitute.For<ISeeder>();
        seeder2.Order.Returns(2);
        seeder2.SeedAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        var sut = new DatabaseSeeder(
            [seeder1, seeder2],
            NullLogger<DatabaseSeeder>.Instance);

        await sut.SeedAsync();

        await seeder1.Received(1).SeedAsync(Arg.Any<CancellationToken>());
        await seeder2.Received(1).SeedAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SeedAsync_WhenSeederFails_PropagatesExceptionAndAbortsRemaining()
    {
        var seeder1 = Substitute.For<ISeeder>();
        seeder1.Order.Returns(1);
        seeder1.SeedAsync(Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new InvalidOperationException("Seeder error"));

        var seeder2 = Substitute.For<ISeeder>();
        seeder2.Order.Returns(2);
        seeder2.SeedAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        var sut = new DatabaseSeeder(
            [seeder1, seeder2],
            NullLogger<DatabaseSeeder>.Instance);

        // Act + Assert
        await sut.Invoking(s => s.SeedAsync())
            .Should().ThrowAsync<InvalidOperationException>();

        // Seeder2 must NOT have been called.
        await seeder2.DidNotReceive().SeedAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SeedAsync_WithNoSeeders_CompletesWithoutError()
    {
        var sut = new DatabaseSeeder(
            Enumerable.Empty<ISeeder>(),
            NullLogger<DatabaseSeeder>.Instance);

        await sut.Invoking(s => s.SeedAsync())
            .Should().NotThrowAsync();
    }

    [Fact]
    public async Task SeedAsync_SeedersWithEqualOrder_AreAllCalled()
    {
        // Two seeders with the same order number — both must still run.
        var seeder1 = Substitute.For<ISeeder>();
        seeder1.Order.Returns(5);
        seeder1.SeedAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        var seeder2 = Substitute.For<ISeeder>();
        seeder2.Order.Returns(5);
        seeder2.SeedAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        var sut = new DatabaseSeeder(
            [seeder1, seeder2],
            NullLogger<DatabaseSeeder>.Instance);

        await sut.SeedAsync();

        await seeder1.Received(1).SeedAsync(Arg.Any<CancellationToken>());
        await seeder2.Received(1).SeedAsync(Arg.Any<CancellationToken>());
    }
}
