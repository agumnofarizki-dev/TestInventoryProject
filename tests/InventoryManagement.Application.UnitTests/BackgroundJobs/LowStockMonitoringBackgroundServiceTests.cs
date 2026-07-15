using System.Reflection;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Application.UnitTests.Common;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;
using InventoryManagement.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace InventoryManagement.Application.UnitTests.BackgroundJobs;

/// <summary>
/// Unit tests for <see cref="LowStockMonitoringBackgroundService"/>.
///
/// <para>
/// <strong>Strategy:</strong>
/// Business logic lives in <c>ExecuteJobAsync</c> (<c>protected override</c>).
/// Tests invoke it directly via reflection to keep assertions focused on
/// observable side-effects without waiting for timer delays.
/// </para>
/// </summary>
public sealed class LowStockMonitoringBackgroundServiceTests : IAsyncDisposable
{
    // ── Shared fixtures ────────────────────────────────────────────────────────

    private static readonly Guid CreatedBy = Guid.NewGuid();
    private static readonly DateTime FixedNow = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid CategoryId  = Guid.NewGuid();

    // ── Dependencies ───────────────────────────────────────────────────────────

    private readonly IApplicationDbContext                              _context  = Substitute.For<IApplicationDbContext>();
    private readonly ILogger<LowStockMonitoringBackgroundService>       _logger   = Substitute.For<ILogger<LowStockMonitoringBackgroundService>>();
    private readonly BackgroundJobStatusTracker                         _tracker  = new();
    private readonly IServiceScopeFactory                               _scopeFactory;
    private readonly LowStockMonitoringBackgroundService                _sut;

    // ── Constructor ────────────────────────────────────────────────────────────

    public LowStockMonitoringBackgroundServiceTests()
    {
        _scopeFactory = BuildScopeFactory(_context);

        var settings = Options.Create(new BackgroundJobSettings
        {
            CacheCleanupIntervalMinutes  = 60,
            LowStockCheckIntervalMinutes = 30,
            InitialDelaySeconds          = 0,
        });

        _sut = new LowStockMonitoringBackgroundService(_scopeFactory, settings, _logger, _tracker);
    }

    // ── No low-stock products ──────────────────────────────────────────────────

    [Fact]
    public async Task ExecuteJobAsync_WhenNoLowStockProducts_LogsHealthyMessage()
    {
        SetupProducts([]);

        await InvokeExecuteJobAsync(_sut, CancellationToken.None);

        _logger.Received().Log(
            LogLevel.Information,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("inventory is healthy")),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task ExecuteJobAsync_WhenNoLowStockProducts_DoesNotLogWarning()
    {
        SetupProducts([]);

        await InvokeExecuteJobAsync(_sut, CancellationToken.None);

        _logger.DidNotReceive().Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object>(),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>());
    }

    // ── Low-stock products present ─────────────────────────────────────────────

    [Fact]
    public async Task ExecuteJobAsync_WhenLowStockProductsExist_LogsWarning()
    {
        var lowStockProduct = BuildProduct(name: "Widget A", stock: 2, threshold: 5);
        SetupProducts([lowStockProduct]);

        await InvokeExecuteJobAsync(_sut, CancellationToken.None);

        _logger.Received().Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("1") && o.ToString()!.Contains("below threshold")),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task ExecuteJobAsync_WhenLowStockProductsExist_LogsMultipleWarnings()
    {
        var products = new List<Product>
        {
            BuildProduct(name: "Widget C", stock: 0, threshold: 5),
            BuildProduct(name: "Widget D", stock: 1, threshold: 5),
            BuildProduct(name: "Widget E", stock: 2, threshold: 5),
        };
        SetupProducts(products);

        await InvokeExecuteJobAsync(_sut, CancellationToken.None);

        // At minimum one summary warning should be logged.
        _logger.Received().Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Is<object>(o => o.ToString()!.Contains("3") && o.ToString()!.Contains("below threshold")),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>());
    }

    // ── Exception handling ─────────────────────────────────────────────────────

    [Fact]
    public async Task ExecuteJobAsync_WhenDbContextThrows_PropagatesException()
    {
        _context.Products.Returns<DbSet<Product>>(_ => throw new InvalidOperationException("DB unavailable"));

        var act = () => InvokeExecuteJobAsync(_sut, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    // ── CancellationToken ──────────────────────────────────────────────────────

    [Fact]
    public async Task StartAsync_WithAlreadyCancelledToken_CompletesWithoutQueryingDb()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await _sut.StartAsync(cts.Token);
        await _sut.StopAsync(CancellationToken.None);

        // Cancelled before initial delay → Products should never be touched.
        _ = _context.DidNotReceive().Products;
    }

    [Fact]
    public async Task StopAsync_WhenJobIsRunning_CompletesGracefully()
    {
        SetupProducts([]);
        using var cts = new CancellationTokenSource();

        await _sut.StartAsync(cts.Token);
        await Task.Delay(150);

        var act = () => _sut.StopAsync(CancellationToken.None);
        await act.Should().CompleteWithinAsync(TimeSpan.FromSeconds(3));

        // Status tracker should have been updated by the base-class loop.
        var execution = _tracker.GetLatest("LowStockMonitoring");
        execution.Should().NotBeNull();
        execution!.Succeeded.Should().BeTrue();
    }

    // ── Dispose ────────────────────────────────────────────────────────────────

    public async ValueTask DisposeAsync()
    {
        await _sut.StopAsync(CancellationToken.None);
        _sut.Dispose();
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    private static Task InvokeExecuteJobAsync(
        LowStockMonitoringBackgroundService service,
        CancellationToken                   ct)
    {
        var method = typeof(LowStockMonitoringBackgroundService)
            .GetMethod("ExecuteJobAsync", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("ExecuteJobAsync not found via reflection.");

        return (Task)method.Invoke(service, [ct])!;
    }

    private void SetupProducts(List<Product> products)
    {
        var dbSet = DbSetMockHelper.Create(products);
        _context.Products.Returns(dbSet);
    }

    private static IServiceScopeFactory BuildScopeFactory(IApplicationDbContext context)
    {
        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider
            .GetService(typeof(IApplicationDbContext))
            .Returns(context);

        var scope = Substitute.For<IServiceScope>();
        scope.ServiceProvider.Returns(serviceProvider);

        var factory = Substitute.For<IServiceScopeFactory>();
        factory.CreateScope().Returns(scope);

        return factory;
    }

    /// <summary>
    /// Builds a <see cref="Product"/> with a stock level at or below its threshold
    /// so it appears in the low-stock query.
    /// </summary>
    private static Product BuildProduct(
        string name,
        int    stock,
        int    threshold,
        string? sku = null)
        => new(
            name:              name,
            description:       null,
            sku:               Sku.Of(sku ?? $"SKU-{Guid.NewGuid():N}"[..10].ToUpperInvariant()),
            barcode:           null,
            price:             Money.Of(10m),
            costPrice:         null,
            initialStock:      stock,
            lowStockThreshold: threshold,
            categoryId:        CategoryId,
            supplierId:        null,
            createdBy:         CreatedBy,
            timestamp:         FixedNow);
}
