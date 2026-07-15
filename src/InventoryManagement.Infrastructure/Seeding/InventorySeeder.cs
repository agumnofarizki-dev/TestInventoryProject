using Bogus;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InventoryManagement.Infrastructure.Seeding;

/// <summary>
/// Seeds sample inventory transactions for every product that has none.
///
/// <para>
/// All stock movements go through <c>Product.StockIn()</c> / <c>Product.StockOut()</c>
/// so that domain invariants are enforced and <c>Product.CurrentStock</c> always
/// matches the sum of all transactions.
/// </para>
///
/// <para>
/// <see href="https://github.com/bchavez/Bogus">Bogus</see> generates realistic
/// quantities, reference numbers, notes, and dates spread across the past 90 days.
/// A fixed seed makes the generated ledger deterministic across restarts.
/// </para>
///
/// <para>
/// Products are bucketed into three profiles so the Dashboard always displays
/// meaningful data immediately after first startup:
/// <list type="bullet">
///   <item><b>High-movement</b> — the first two products in each category: heavy
///         StockIn / StockOut traffic → appear in <em>Top Moving Products</em>.</item>
///   <item><b>Low-stock</b> — the third product in each category: stock is driven
///         below <c>LowStockThreshold</c> → appear in <em>Low Stock</em>.</item>
///   <item><b>Standard</b> — the fourth product in each category: moderate stock
///         with a few outbound movements.</item>
/// </list>
/// </para>
///
/// <para>Idempotent: a product is skipped if it already has any transactions.</para>
/// </summary>
internal sealed class InventorySeeder : ISeeder
{
    private const int FakerSeed = 42;

    private readonly IApplicationDbContext _context;
    private readonly ILogger<InventorySeeder> _logger;

    public int Order => 6;

    public InventorySeeder(IApplicationDbContext context, ILogger<InventorySeeder> logger)
    {
        _context = context;
        _logger  = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        // Resolve the admin user's actual Id so the FK constraint is satisfied.
        var actorId = await _context.Users
            .Where(u => u.UserName == UserSeeder.AdminUserName)
            .Select(u => u.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (actorId == Guid.Empty)
            throw new InvalidOperationException(
                $"Admin user '{UserSeeder.AdminUserName}' not found. Ensure UserSeeder runs before InventorySeeder.");

        var faker   = new Faker("en") { Random = new Randomizer(FakerSeed) };
        var now     = DateTime.UtcNow;

        // Load every product that has no transactions yet.
        var productsWithoutTransactions = await _context.Products
            .Where(p => !_context.InventoryTransactions.Any(t => t.ProductId == p.Id))
            .ToListAsync(cancellationToken);

        if (productsWithoutTransactions.Count == 0)
        {
            _logger.LogDebug("All products already have transactions — inventory seeding skipped.");
            return;
        }

        var allTransactions = new List<InventoryTransaction>();

        // Assign profile by product position within its category.
        // Since ProductSeeder uses sequential SKUs (ELEC-001, ELEC-002, …) the
        // ordering below corresponds to: [0]=high, [1]=high, [2]=low-stock, [3]=standard.
        var productsByCategoryOrder = productsWithoutTransactions
            .GroupBy(p => p.CategoryId)
            .SelectMany(g => g.Select((p, idx) => (Product: p, IndexInCategory: idx)))
            .ToList();

        foreach (var (product, indexInCategory) in productsByCategoryOrder)
        {
            List<InventoryTransaction> productTx;

            if (indexInCategory < 2)
                productTx = GenerateHighMovement(product, faker, actorId, now);
            else if (indexInCategory == 2)
                productTx = GenerateLowStock(product, faker, actorId, now);
            else
                productTx = GenerateStandard(product, faker, actorId, now);

            allTransactions.AddRange(productTx);

            _logger.LogInformation(
                "Product '{Sku}' — {Count} transactions queued (CurrentStock={Stock}).",
                product.Sku.Value, productTx.Count, product.CurrentStock);
        }

        if (allTransactions.Count > 0)
        {
            _context.InventoryTransactions.AddRange(allTransactions);
            await _context.SaveChangesAsync(cancellationToken);
        }

        _logger.LogInformation(
            "{TxCount} transaction(s) seeded across {ProductCount} product(s).",
            allTransactions.Count, productsWithoutTransactions.Count);
    }

    // ── Profile generators ────────────────────────────────────────────────────

    /// <summary>
    /// High-movement: large initial StockIn, multiple StockOut waves, mid-period
    /// restocking StockIn.  These products show up in <em>Top Moving Products</em>.
    /// </summary>
    private static List<InventoryTransaction> GenerateHighMovement(
        Product product, Faker faker, Guid actorId, DateTime now)
    {
        var txList = new List<InventoryTransaction>();

        // Wave 1 — initial receipt (60–90 days ago)
        var initQty  = faker.Random.Int(60, 120);
        var initDate = faker.Date.Between(now.AddDays(-90), now.AddDays(-70));
        txList.Add(product.StockIn(initQty, null, PoRef(faker), InboundNote(faker), actorId, initDate));

        // Wave 2 — first dispatch (50–70 days ago)
        var out1Qty  = faker.Random.Int(10, Math.Max(11, product.CurrentStock / 3));
        var out1Date = faker.Date.Between(initDate.AddDays(3), now.AddDays(-55));
        txList.Add(product.StockOut(out1Qty, SoRef(faker), OutboundNote(faker), actorId, out1Date));

        // Wave 3 — second dispatch (30–50 days ago)
        var out2Qty  = faker.Random.Int(8, Math.Max(9, product.CurrentStock / 3));
        var out2Date = faker.Date.Between(out1Date.AddDays(5), now.AddDays(-30));
        txList.Add(product.StockOut(out2Qty, SoRef(faker), OutboundNote(faker), actorId, out2Date));

        // Wave 4 — mid-period restock (20–35 days ago)
        var restock  = faker.Random.Int(30, 70);
        var restockDate = faker.Date.Between(out2Date.AddDays(3), now.AddDays(-20));
        txList.Add(product.StockIn(restock, null, PoRef(faker), InboundNote(faker), actorId, restockDate));

        // Wave 5 — recent dispatch (5–18 days ago)
        var out3Qty  = faker.Random.Int(5, Math.Max(6, product.CurrentStock / 4));
        var out3Date = faker.Date.Between(restockDate.AddDays(2), now.AddDays(-5));
        txList.Add(product.StockOut(out3Qty, SoRef(faker), OutboundNote(faker), actorId, out3Date));

        return txList;
    }

    /// <summary>
    /// Low-stock: initial StockIn followed by aggressive StockOut movements that
    /// drive CurrentStock below LowStockThreshold.  These products appear in
    /// <em>Low Stock</em>.
    /// </summary>
    private static List<InventoryTransaction> GenerateLowStock(
        Product product, Faker faker, Guid actorId, DateTime now)
    {
        var txList = new List<InventoryTransaction>();

        // Initial receipt (80–90 days ago)
        var initQty  = faker.Random.Int(product.LowStockThreshold + 6, product.LowStockThreshold + 20);
        var initDate = faker.Date.Between(now.AddDays(-90), now.AddDays(-80));
        txList.Add(product.StockIn(initQty, null, PoRef(faker), InboundNote(faker), actorId, initDate));

        // Dispatch 1 (55–70 days ago) — takes stock close to threshold
        var out1Target = product.LowStockThreshold + faker.Random.Int(2, 5);
        var out1Qty    = Math.Max(1, product.CurrentStock - out1Target);
        if (out1Qty > 0)
        {
            var out1Date = faker.Date.Between(initDate.AddDays(5), now.AddDays(-55));
            txList.Add(product.StockOut(out1Qty, SoRef(faker), OutboundNote(faker), actorId, out1Date));
        }

        // Dispatch 2 (10–25 days ago) — drives stock below threshold
        var belowThreshold = Math.Max(1, faker.Random.Int(1, Math.Max(2, product.LowStockThreshold - 1)));
        if (belowThreshold <= product.CurrentStock)
        {
            var out2Qty  = product.CurrentStock - (belowThreshold - 1);
            var out2Date = faker.Date.Between(now.AddDays(-25), now.AddDays(-10));
            if (out2Qty > 0 && out2Qty <= product.CurrentStock)
                txList.Add(product.StockOut(out2Qty, SoRef(faker), OutboundNote(faker), actorId, out2Date));
        }

        return txList;
    }

    /// <summary>
    /// Standard: modest initial StockIn with light StockOut activity.
    /// CurrentStock remains healthy.
    /// </summary>
    private static List<InventoryTransaction> GenerateStandard(
        Product product, Faker faker, Guid actorId, DateTime now)
    {
        var txList = new List<InventoryTransaction>();

        // Initial receipt (60–88 days ago)
        var initQty  = faker.Random.Int(20, 60);
        var initDate = faker.Date.Between(now.AddDays(-88), now.AddDays(-60));
        txList.Add(product.StockIn(initQty, null, PoRef(faker), InboundNote(faker), actorId, initDate));

        // One or two light dispatches
        var dispatches = faker.Random.Int(1, 2);
        var lastDate   = initDate;

        for (var d = 0; d < dispatches; d++)
        {
            var outQty  = faker.Random.Int(2, Math.Max(3, product.CurrentStock / 5));
            var outDate = faker.Date.Between(lastDate.AddDays(7), now.AddDays(-2));
            if (outQty <= product.CurrentStock)
            {
                txList.Add(product.StockOut(outQty, SoRef(faker), OutboundNote(faker), actorId, outDate));
                lastDate = outDate;
            }
        }

        return txList;
    }

    // ── Reference / note helpers ──────────────────────────────────────────────

    private static string PoRef(Faker f) =>
        $"PO-{f.Random.Int(2025, 2026)}-{f.Random.Int(1000, 9999)}";

    private static string SoRef(Faker f) =>
        $"SO-{f.Random.Int(2025, 2026)}-{f.Random.Int(1000, 9999)}";

    private static string InboundNote(Faker f) =>
        f.PickRandom(
            "Initial stock receipt",
            "Supplier delivery",
            "Purchase order fulfillment",
            "Restocking delivery",
            "Quarterly replenishment",
            "Inventory adjustment — units found in storage");

    private static string OutboundNote(Faker f) =>
        f.PickRandom(
            "Customer order fulfillment",
            "Internal department request",
            "New hire onboarding kit",
            "Office expansion project",
            "Remote work equipment",
            "Replacement for defective unit",
            "Branch office deployment");
}

