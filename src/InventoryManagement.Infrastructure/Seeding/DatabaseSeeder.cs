using Microsoft.Extensions.Logging;

namespace InventoryManagement.Infrastructure.Seeding;

/// <summary>
/// Orchestrates all registered <see cref="ISeeder"/> implementations in
/// ascending <see cref="ISeeder.Order"/>.
///
/// <para>
/// The class is intentionally thin — it contains no seeding logic itself.
/// Adding a new seeder requires only implementing <see cref="ISeeder"/> and
/// registering it in DI; no changes to this class are needed.
/// </para>
/// </summary>
public sealed class DatabaseSeeder : IDatabaseSeeder
{
    private readonly IEnumerable<ISeeder> _seeders;
    private readonly ILogger<DatabaseSeeder> _logger;

    public DatabaseSeeder(IEnumerable<ISeeder> seeders, ILogger<DatabaseSeeder> logger)
    {
        _seeders = seeders;
        _logger  = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Database seeding started.");

        foreach (var seeder in _seeders.OrderBy(s => s.Order))
        {
            var name = seeder.GetType().Name;
            _logger.LogInformation("Running {Seeder} (Order={Order}).", name, seeder.Order);

            try
            {
                await seeder.SeedAsync(cancellationToken);
                _logger.LogInformation("{Seeder} completed successfully.", name);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "{Seeder} failed — seeding aborted.", name);
                throw;
            }
        }

        _logger.LogInformation("Database seeding finished.");
    }
}
