namespace InventoryManagement.Domain.Enums;

/// <summary>
/// Describes the type of change recorded in an AuditLog entry.
/// Stored as a string in the database for human readability.
/// </summary>
public enum AuditAction
{
    Create = 1,
    Update = 2,
    Delete = 3,
    Restore = 4,
    Login = 5,
    Logout = 6,

    // Stock movement actions — correspond to InventoryTransaction types.
    // Included in the DB CHECK constraint and required for inventory audit trails.
    StockIn = 7,
    StockOut = 8
}
