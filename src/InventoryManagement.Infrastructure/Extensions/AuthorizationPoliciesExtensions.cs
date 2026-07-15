using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryManagement.Infrastructure.Extensions;

/// <summary>
/// Extension methods for registering ASP.NET Core authorization policies.
///
/// <para>
/// All application policies are declared here so that:
/// <list type="bullet">
///   <item>Policy names are defined in one place (<see cref="Policies"/>).</item>
///   <item>Controllers and minimal-API endpoints reference only the string
///         constants, not the role logic.</item>
///   <item><c>Program.cs</c> remains minimal — a single
///         <c>services.AddAuthorizationPolicies()</c> call registers everything.</item>
/// </list>
/// </para>
/// </summary>
public static class AuthorizationPoliciesExtensions
{
    /// <summary>Policy constants. Reference these in <c>[Authorize(Policy = ...)]</c> attributes.</summary>
    public static class Policies
    {
        /// <summary>Admin role only. Full system access.</summary>
        public const string AdminOnly = "AdminOnly";

        /// <summary>Admin or Manager. Inventory and catalog write access.</summary>
        public const string WarehouseManager = "WarehouseManager";

        /// <summary>Any authenticated staff member. Stock movement recording.</summary>
        public const string WarehouseStaff = "WarehouseStaff";

        /// <summary>Any authenticated user. Read-only data access.</summary>
        public const string ReadOnly = "ReadOnly";
    }

    /// <summary>Role name constants used in policy requirements and seeding.</summary>
    public static class Roles
    {
        public const string Admin   = "Admin";
        public const string Manager = "Manager";
        public const string Staff   = "Staff";
    }

    /// <summary>
    /// Registers all authorization policies with the DI container.
    /// </summary>
    public static IServiceCollection AddAuthorizationPolicies(
        this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()

            // FallbackPolicy — applied to any endpoint without its own [Authorize]
            // or [AllowAnonymous].  Requires an authenticated user so that the JWT
            // Bearer middleware challenges invalid/absent tokens at the HTTP level
            // (via OnChallenge) before a request reaches a controller or MediatR.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build())

            // AdminOnly — system administration, user management.
            .AddPolicy(Policies.AdminOnly, policy =>
                policy.RequireRole(Roles.Admin))

            // WarehouseManager — can manage catalog (products, categories, suppliers)
            // and view all inventory data.
            .AddPolicy(Policies.WarehouseManager, policy =>
                policy.RequireRole(Roles.Admin, Roles.Manager))

            // WarehouseStaff — can record stock movements and view inventory.
            .AddPolicy(Policies.WarehouseStaff, policy =>
                policy.RequireRole(Roles.Admin, Roles.Manager, Roles.Staff))

            // ReadOnly — any authenticated user can query catalog and inventory data.
            .AddPolicy(Policies.ReadOnly, policy =>
                policy.RequireAuthenticatedUser());

        return services;
    }
}
