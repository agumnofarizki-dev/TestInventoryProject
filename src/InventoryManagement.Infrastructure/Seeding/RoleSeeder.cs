using InventoryManagement.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace InventoryManagement.Infrastructure.Seeding;

/// <summary>
/// Ensures the four application roles exist in the database.
///
/// <para>
/// Uses <see cref="RoleManager{TRole}"/> so that <c>NormalizedName</c> and
/// <c>ConcurrencyStamp</c> are set correctly by the Identity infrastructure —
/// no manual string normalisation is performed here.
/// </para>
///
/// <para>Idempotent: roles that already exist are silently skipped.</para>
/// </summary>
internal sealed class RoleSeeder : ISeeder
{
    /// <summary>
    /// The canonical role names used throughout the application.
    /// Must match the policy names declared in <c>AuthorizationPoliciesExtensions</c>.
    /// </summary>
    public static readonly IReadOnlyList<string> ApplicationRoles =
    [
        "Admin",
        "WarehouseManager",
        "WarehouseStaff",
        "Viewer",
    ];

    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly ILogger<RoleSeeder> _logger;

    public int Order => 1;

    public RoleSeeder(RoleManager<ApplicationRole> roleManager, ILogger<RoleSeeder> logger)
    {
        _roleManager = roleManager;
        _logger      = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        foreach (var roleName in ApplicationRoles)
        {
            if (await _roleManager.RoleExistsAsync(roleName))
            {
                _logger.LogDebug("Role '{Role}' already exists — skipped.", roleName);
                continue;
            }

            var role   = new ApplicationRole(roleName);
            var result = await _roleManager.CreateAsync(role);

            if (result.Succeeded)
                _logger.LogInformation("Role '{Role}' created.", roleName);
            else
                _logger.LogWarning(
                    "Failed to create role '{Role}': {Errors}.",
                    roleName,
                    string.Join(", ", result.Errors.Select(e => e.Description)));
        }
    }
}
