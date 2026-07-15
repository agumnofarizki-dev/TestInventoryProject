using Microsoft.AspNetCore.Identity;

namespace InventoryManagement.Domain.Entities;

/// <summary>
/// Application role.
/// Inherits IdentityRole&lt;Guid&gt; directly with no additional properties.
///
/// ──────────────────────────────────────────────────────────────────────────────
/// Why no additional properties
/// ──────────────────────────────────────────────────────────────────────────────
/// IdentityRole&lt;Guid&gt; already provides everything the system currently requires:
///
///   Name            — human-readable identifier ("Admin", "Manager", "Staff")
///   NormalizedName  — uppercase lookup key used by RoleManager
///   ConcurrencyStamp — optimistic concurrency token managed by RoleManager
///   Id              — Guid PK generated at role creation
///
/// The database design does not define a description, permission bitmask, or any
/// other role metadata. Adding properties for non-existent requirements would
/// violate YAGNI and pollute the schema with nullable columns.
///
/// If the system later requires role-level permissions, display names, or
/// descriptions, ApplicationRole is the correct extension point — those
/// properties can be added here without changing the Identity infrastructure.
///
/// ──────────────────────────────────────────────────────────────────────────────
/// Seeded roles
/// ──────────────────────────────────────────────────────────────────────────────
/// The three application roles (Admin, Manager, Staff) will be seeded via
/// RoleManager&lt;ApplicationRole&gt; in the Seed infrastructure layer, not encoded
/// as a C# enum column on the user row. This gives full Identity claims/role
/// management with no schema migration cost when roles change.
/// </summary>
public sealed class ApplicationRole : IdentityRole<Guid>
{
    // ── EF Core / Identity constructor ────────────────────────────────────────
    public ApplicationRole() { }

    /// <summary>Creates a named role. Used during data seeding.</summary>
    public ApplicationRole(string roleName) : base(roleName)
    {
        // IdentityRole base constructor sets Name and generates a new ConcurrencyStamp.
        // RoleManager.CreateAsync will normalise and persist this role.
        Id = Guid.NewGuid();
    }
}
