namespace InventoryManagement.Domain.Enums;

/// <summary>
/// Controls what actions a user may perform in the system.
/// Stored as a string (varchar) in the database for readability and migration safety.
/// </summary>
public enum UserRole
{
    Admin = 1,
    Manager = 2,
    Staff = 3
}
