using Bogus;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InventoryManagement.Infrastructure.Seeding;

/// <summary>
/// Seeds the five standard product categories.
///
/// <para>
/// Category <em>names</em> are fixed domain terms (Electronics, Networking, …) so
/// that the rest of the codebase can depend on them.  Descriptions are generated
/// by <see href="https://github.com/bchavez/Bogus">Bogus</see> with a fixed seed
/// so the same text is produced on every run.
/// </para>
///
/// <para>Idempotent: a category is skipped if a record with the same name already exists.</para>
/// </summary>
internal sealed class CategorySeeder : ISeeder
{
    /// <summary>Fixed seed for Bogus — guarantees identical descriptions across restarts.</summary>
    private const int FakerSeed = 42;

    /// <summary>
    /// A deterministic, recognisable Guid used as the CreatedBy audit field for
    /// all system-seeded entities.
    /// </summary>
    internal static readonly Guid SeedActorId =
        new("00000000-0000-0000-0000-000000000001");

    // Category names are domain-specific constants; descriptions are Faker-generated.
    private static readonly string[] CategoryNames =
    [
        "Electronics",
        "Office Supplies",
        "Networking",
        "Accessories",
        "Furniture",
    ];

    private readonly IApplicationDbContext _context;
    private readonly ILogger<CategorySeeder> _logger;

    public int Order => 3;

    public CategorySeeder(IApplicationDbContext context, ILogger<CategorySeeder> logger)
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
                $"Admin user '{UserSeeder.AdminUserName}' not found. Ensure UserSeeder runs before CategorySeeder.");

        var faker   = new Faker("en") { Random = new Randomizer(FakerSeed) };
        var now     = DateTime.UtcNow;
        var created = 0;

        foreach (var name in CategoryNames)
        {
            var exists = await _context.Categories
                .AnyAsync(c => c.Name == name, cancellationToken);

            if (exists)
            {
                _logger.LogDebug("Category '{Name}' already exists — skipped.", name);
                continue;
            }

            // Bogus generates a realistic product-category blurb for the description.
            var description = faker.Commerce.Department() + " — " + faker.Lorem.Sentence(6);
            var category    = new Category(name, description, actorId, now);

            _context.Categories.Add(category);
            created++;
            _logger.LogInformation("Category '{Name}' queued for creation.", name);
        }

        if (created > 0)
            await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("{Count} category/categories seeded.", created);
    }
}

