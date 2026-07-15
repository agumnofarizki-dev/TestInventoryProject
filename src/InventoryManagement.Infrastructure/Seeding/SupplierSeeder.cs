using Bogus;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using DomainEmail = InventoryManagement.Domain.ValueObjects.Email;

namespace InventoryManagement.Infrastructure.Seeding;

/// <summary>
/// Seeds five sample suppliers using <see href="https://github.com/bchavez/Bogus">Bogus</see>-generated
/// realistic contact details.
///
/// <para>
/// A fixed Faker seed guarantees that the same supplier names — and therefore
/// the same idempotency keys — are produced on every application restart.
/// </para>
///
/// <para>Idempotent: a supplier is skipped if a record with the same name already exists.</para>
/// </summary>
internal sealed class SupplierSeeder : ISeeder
{
    private const int FakerSeed     = 42;
    private const int SupplierCount = 5;

    private readonly IApplicationDbContext _context;
    private readonly ILogger<SupplierSeeder> _logger;

    public int Order => 4;

    public SupplierSeeder(IApplicationDbContext context, ILogger<SupplierSeeder> logger)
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
                $"Admin user '{UserSeeder.AdminUserName}' not found. Ensure UserSeeder runs before SupplierSeeder.");

        var faker   = new Faker("en") { Random = new Randomizer(FakerSeed) };
        var now     = DateTime.UtcNow;
        var created = 0;

        for (var i = 0; i < SupplierCount; i++)
        {
            var name = faker.Company.CompanyName();

            var exists = await _context.Suppliers
                .AnyAsync(s => s.Name == name, cancellationToken);

            if (exists)
            {
                _logger.LogDebug("Supplier '{Name}' already exists — skipped.", name);
                // Advance the Faker state for all fields we would have consumed,
                // so subsequent iterations remain deterministic.
                ConsumeRemainingFields(faker);
                continue;
            }

            // Derive an email domain from the company name — strip non-alphanumeric chars.
            var domainPart = System.Text.RegularExpressions.Regex
                .Replace(name.ToLowerInvariant(), @"[^a-z0-9]", "")
                .TrimStart('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            if (domainPart.Length < 3) domainPart = $"supplier{i + 1}";

            // E.164 format: +1 followed by a valid 10-digit US number.
            var areaCode    = faker.Random.Int(200, 999);
            var localNumber = faker.Random.Int(1_000_000, 9_999_999);
            var phone       = $"+1{areaCode}{localNumber}";

            var supplier = new Supplier(
                name,
                DomainEmail.Of($"orders@{domainPart}.com"),
                PhoneNumber.Of(phone),
                Address.Of(
                    faker.Address.StreetAddress(),
                    faker.Address.City(),
                    faker.Address.StateAbbr(),
                    faker.Address.ZipCode("#####"),
                    "USA"),
                contactPerson: $"{faker.Name.FirstName()} {faker.Name.LastName()}",
                notes: null,
                actorId,
                now);

            _context.Suppliers.Add(supplier);
            created++;
            _logger.LogInformation("Supplier '{Name}' queued for creation.", name);
        }

        if (created > 0)
            await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("{Count} supplier(s) seeded.", created);
    }

    /// <summary>
    /// Advances the Faker random state by consuming the same number of random values
    /// that a full supplier generation would consume, keeping subsequent iterations
    /// deterministic when a supplier is skipped due to already existing.
    /// </summary>
    private static void ConsumeRemainingFields(Faker faker)
    {
        faker.Random.Int(200, 999);      // area code
        faker.Random.Int(1_000_000, 9_999_999); // local number
        faker.Address.StreetAddress();
        faker.Address.City();
        faker.Address.StateAbbr();
        faker.Address.ZipCode("#####");
        faker.Name.FirstName();
        faker.Name.LastName();
    }
}
