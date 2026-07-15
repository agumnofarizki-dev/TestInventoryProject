using Bogus;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InventoryManagement.Infrastructure.Seeding;

/// <summary>
/// Seeds 20 sample products (4 per category) using
/// <see href="https://github.com/bchavez/Bogus">Bogus</see>.
///
/// <para>
/// SKUs follow a deterministic <c>{CAT_PREFIX}-{seq:D3}</c> pattern so the
/// idempotency check (<c>p.Sku == sku</c>) is stable across restarts.
/// All other fields — name, description, prices — are Faker-generated with a
/// fixed seed, producing identical values on every run.
/// </para>
///
/// <para>
/// Products are created with <c>initialStock = 0</c>.  <see cref="InventorySeeder"/>
/// (Order 6) calls <c>Product.StockIn()</c> / <c>Product.StockOut()</c> to build
/// up the stock ledger so that <c>CurrentStock</c> always equals the sum of
/// all transactions.
/// </para>
///
/// <para>Idempotent: a product is skipped if a record with the same SKU already exists.</para>
/// </summary>
internal sealed class ProductSeeder : ISeeder
{
    private const int FakerSeed         = 42;
    private const int ProductsPerCategory = 100;

    // Five categories × 100 products each = 500 products total.
    private static readonly (string CategoryName, string SkuPrefix)[] CategorySlots =
    [
        ("Electronics",    "ELEC"),
        ("Networking",     "NET"),
        ("Accessories",    "ACC"),
        ("Office Supplies", "OFF"),
        ("Furniture",      "FURN"),
    ];

    private readonly IApplicationDbContext _context;
    private readonly ILogger<ProductSeeder> _logger;

    public int Order => 5;

    public ProductSeeder(IApplicationDbContext context, ILogger<ProductSeeder> logger)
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
                $"Admin user '{UserSeeder.AdminUserName}' not found. Ensure UserSeeder runs before ProductSeeder.");

        var faker   = new Faker("en") { Random = new Randomizer(FakerSeed) };
        var now     = DateTime.UtcNow;

        // Load all categories and suppliers once — avoids N+1 queries.
        var categories = await _context.Categories
            .ToDictionaryAsync(c => c.Name, c => c.Id, cancellationToken);

        var supplierIds = await _context.Suppliers
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        var created = 0;

        for (var slotIndex = 0; slotIndex < CategorySlots.Length; slotIndex++)
        {
            var (categoryName, skuPrefix) = CategorySlots[slotIndex];

            if (!categories.TryGetValue(categoryName, out var categoryId))
            {
                _logger.LogWarning(
                    "Category '{Category}' not found — skipping its products.", categoryName);
                continue;
            }

            for (var seq = 1; seq <= ProductsPerCategory; seq++)
            {
                var skuValue = $"{skuPrefix}-{seq:D3}";
                var sku      = Sku.Of(skuValue);

                var skuExists = await _context.Products
                    .AnyAsync(p => p.Sku == sku, cancellationToken);

                if (skuExists)
                {
                    _logger.LogDebug("Product '{Sku}' already exists — skipped.", skuValue);
                    // Consume Faker state so subsequent products remain deterministic.
                    ConsumeProductFields(faker);
                    continue;
                }

                var name        = faker.Commerce.ProductName();
                var description = faker.Lorem.Sentence(10);
                var costPrice   = Math.Round(faker.Random.Decimal(5, 1200), 2);
                var sellPrice   = Math.Round(costPrice * faker.Random.Decimal(1.20m, 1.80m), 2);
                var threshold   = faker.Random.Int(2, 20);
                // Deterministic barcode derived from slot/seq — prevents duplicate-key
                // violations when ProductsPerCategory is large (random collisions occur).
                var barcode     = $"{slotIndex * 10_000 + seq:D12}";  // e.g. "000010001" → "000000010001"

                // Pick a random supplier if any exist; products are valid without one.
                Guid? supplierId = supplierIds.Count > 0
                    ? supplierIds[faker.Random.Int(0, supplierIds.Count - 1)]
                    : null;

                var product = new Product(
                    name,
                    description,
                    sku,
                    Barcode.Of(barcode),
                    Money.Of(sellPrice),
                    Money.Of(costPrice),
                    initialStock:      0,   // InventorySeeder manages all stock movements
                    threshold,
                    categoryId,
                    supplierId,
                    actorId,
                    now);

                _context.Products.Add(product);
                created++;
                _logger.LogInformation(
                    "Product '{Sku}' ({Name}) queued for creation.", skuValue, name);
            }
        }

        if (created > 0)
            await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("{Count} product(s) seeded.", created);
    }

    /// <summary>
    /// Advances the Faker random state by the same number of calls that a full
    /// product generation would consume.  Called when a product already exists so
    /// that subsequent products remain deterministic.
    /// </summary>
    private static void ConsumeProductFields(Faker faker)
    {
        faker.Commerce.ProductName();
        faker.Lorem.Sentence(10);
        faker.Random.Decimal(5, 1200);
        faker.Random.Decimal(1.20m, 1.80m);
        faker.Random.Int(2, 20);
        // Note: barcode is no longer Faker-generated; no call needed here.
        faker.Random.Int(0, 4); // supplier index
    }
}

