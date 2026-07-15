using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace InventoryManagement.Infrastructure.BackgroundJobs;

/// <summary>
/// Periodically queries the database for products whose stock has fallen to or
/// below their configured low-stock threshold and logs a summary.
///
/// <para>
/// <strong>Scope of this job:</strong>
/// <list type="bullet">
///   <item>Reads the database; never mutates any state.</item>
///   <item>Logs a structured summary (total count, product names / SKUs / stock
///         levels) so that on-call engineers can see the situation in the log
///         aggregator without hitting the database manually.</item>
///   <item>Does NOT send emails, push notifications, or Slack messages — that
///         is a future responsibility to be added here or to a separate
///         notification service.</item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Scoped service access:</strong>
/// <see cref="IApplicationDbContext"/> is a scoped service.  This background
/// service is a singleton (as all <see cref="Microsoft.Extensions.Hosting.IHostedService"/>
/// implementations are), so a new DI scope is created for each execution via
/// <see cref="IServiceScopeFactory"/>.
/// </para>
/// </summary>
public sealed class LowStockMonitoringBackgroundService : BackgroundJobBase
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly BackgroundJobSettings _settings;
    private readonly ILogger<LowStockMonitoringBackgroundService> _logger;

    /// <inheritdoc/>
    protected override string JobName => "LowStockMonitoring";

    /// <inheritdoc/>
    protected override TimeSpan Interval => _settings.LowStockCheckInterval;

    /// <inheritdoc/>
    protected override TimeSpan InitialDelay => _settings.InitialDelay;

    /// <inheritdoc/>
    protected override ILogger Logger => _logger;

    public LowStockMonitoringBackgroundService(
        IServiceScopeFactory                            scopeFactory,
        IOptions<BackgroundJobSettings>                 settings,
        ILogger<LowStockMonitoringBackgroundService>    logger,
        BackgroundJobStatusTracker                      statusTracker)
        : base(statusTracker)
    {
        _scopeFactory = scopeFactory;
        _settings     = settings.Value;
        _logger       = logger;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteJobAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

        // Query all active (non-deleted) products at or below their low-stock threshold.
        // AsNoTracking: read-only query — no change tracking overhead.
        var lowStockItems = await context.Products
            .AsNoTracking()
            .Where(p => !p.IsDeleted && p.CurrentStock <= p.LowStockThreshold)
            .OrderBy(p => p.CurrentStock)
            .ThenBy(p => p.Name)
            .Select(p => new LowStockItem(p.Id, p.Name, p.Sku.Value, p.CurrentStock, p.LowStockThreshold))
            .ToListAsync(cancellationToken);

        if (lowStockItems.Count == 0)
        {
            _logger.LogInformation(
                "LowStockMonitoring: no products below threshold — inventory is healthy");

            return;
        }

        // Log the summary at Warning so it stands out in production dashboards
        // without requiring an Error-level alert.
        _logger.LogWarning(
            "LowStockMonitoring: {LowStockCount} product(s) at or below threshold",
            lowStockItems.Count);

        // Log each product individually at Debug so details are available in
        // verbose log profiles without flooding production logs at Warning.
        foreach (var item in lowStockItems)
        {
            _logger.LogDebug(
                "Low stock — ProductId: {ProductId} | Name: {ProductName} | SKU: {Sku} | " +
                "CurrentStock: {CurrentStock} | Threshold: {LowStockThreshold}",
                item.ProductId,
                item.Name,
                item.Sku,
                item.CurrentStock,
                item.LowStockThreshold);
        }

        // Log the top 5 most critical items at Warning for immediate visibility
        // without flooding the warning log with the full list.
        const int topN = 5;
        var criticalItems = lowStockItems.Take(topN);

        foreach (var item in criticalItems)
        {
            _logger.LogWarning(
                "Critical low stock — {ProductName} ({Sku}): {CurrentStock}/{LowStockThreshold} units",
                item.Name,
                item.Sku,
                item.CurrentStock,
                item.LowStockThreshold);
        }
    }

    /// <summary>
    /// Lightweight projection used by <see cref="ExecuteJobAsync"/> to avoid
    /// loading the full <c>Product</c> entity from the database.
    /// </summary>
    private sealed record LowStockItem(
        Guid   ProductId,
        string Name,
        string Sku,
        int    CurrentStock,
        int    LowStockThreshold);
}
