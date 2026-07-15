namespace InventoryManagement.Infrastructure.Seeding;

/// <summary>
/// Top-level seeding contract resolved from DI in <c>Program.cs</c>.
///
/// <para>
/// Seeding is intentionally Development-only.  The host checks
/// <c>IWebHostEnvironment.IsDevelopment()</c> before resolving this
/// interface so that production deployments are never affected.
/// </para>
/// </summary>
public interface IDatabaseSeeder
{
    /// <summary>
    /// Seeds all configured data sources in dependency order.
    /// Each individual seeder is responsible for its own idempotency check —
    /// calling this method multiple times will never produce duplicate data.
    /// </summary>
    Task SeedAsync(CancellationToken cancellationToken = default);
}
