using InventoryManagement.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace InventoryManagement.Infrastructure.Seeding;

/// <summary>
/// Creates the default administrator account if it does not already exist.
///
/// <para>
/// Password hashing is delegated entirely to <see cref="UserManager{TUser}"/>.
/// No raw password hash is ever stored or computed manually.
/// </para>
///
/// <para>Idempotent: if an account with username <c>admin</c> already exists, the seeder exits immediately.</para>
/// </summary>
internal sealed class UserSeeder : ISeeder
{
    internal const string AdminUserName = "admin";
    internal const string AdminEmail    = "admin@inventory.local";
    private  const string AdminPassword = "Admin123!";
    private  const string AdminRole     = "Admin";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<UserSeeder> _logger;

    public int Order => 2;

    public UserSeeder(UserManager<ApplicationUser> userManager, ILogger<UserSeeder> logger)
    {
        _userManager = userManager;
        _logger      = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var existing = await _userManager.FindByNameAsync(AdminUserName);
        if (existing is not null)
        {
            _logger.LogDebug("Admin user already exists — skipped.");
            return;
        }

        var now  = DateTime.UtcNow;
        var user = new ApplicationUser("Admin", "System", AdminEmail, null, now)
        {
            // Override the default UserName (which mirrors email) with a short login name.
            UserName       = AdminUserName,
            EmailConfirmed = true,
            // Pin the Id so that subsequent seeders can reference it as a valid FK
            // (CategorySeeder.SeedActorId = 00000000-0000-0000-0000-000000000001).
            Id             = CategorySeeder.SeedActorId,
        };

        var createResult = await _userManager.CreateAsync(user, AdminPassword);
        if (!createResult.Succeeded)
        {
            _logger.LogWarning(
                "Failed to create admin user: {Errors}.",
                string.Join(", ", createResult.Errors.Select(e => e.Description)));
            return;
        }

        var roleResult = await _userManager.AddToRoleAsync(user, AdminRole);
        if (roleResult.Succeeded)
            _logger.LogInformation(
                "Admin user '{UserName}' created and assigned to role '{Role}'.",
                AdminUserName, AdminRole);
        else
            _logger.LogWarning(
                "Admin user created but role assignment failed: {Errors}.",
                string.Join(", ", roleResult.Errors.Select(e => e.Description)));
    }
}
