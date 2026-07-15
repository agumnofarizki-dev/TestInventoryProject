namespace InventoryManagement.Infrastructure.Seeding;

/// <summary>
/// Contract for a single-area seeder step.
///
/// <para>
/// <see cref="DatabaseSeeder"/> resolves all registered implementations of this
/// interface and executes them in ascending <see cref="Order"/>.
/// </para>
///
/// <para>
/// To add a new seeder:
/// <list type="number">
///   <item>Create a class implementing <see cref="ISeeder"/> with a unique <see cref="Order"/>.</item>
///   <item>Register it with <c>services.AddScoped&lt;ISeeder, YourSeeder&gt;()</c> inside
///         <c>AddDatabaseSeeding()</c>.</item>
/// </list>
/// </para>
/// </summary>
public interface ISeeder
{
    /// <summary>
    /// Execution priority. Lower numbers run first.
    /// Seeders that depend on data from another seeder must have a higher Order.
    /// </summary>
    int Order { get; }

    /// <summary>Seeds data for one domain area. Must be idempotent.</summary>
    Task SeedAsync(CancellationToken cancellationToken = default);
}
