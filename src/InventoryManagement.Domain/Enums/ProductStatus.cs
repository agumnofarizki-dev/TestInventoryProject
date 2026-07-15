namespace InventoryManagement.Domain.Enums;

/// <summary>
/// Lifecycle state of a product. Controls visibility and ordering eligibility.
/// Stored as a string in the database.
/// </summary>
public enum ProductStatus
{
    /// <summary>Visible, orderable, fully managed.</summary>
    Active = 1,

    /// <summary>Temporarily unavailable; retained in reports.</summary>
    Inactive = 2,

    /// <summary>Reached end-of-life; no longer stocked or ordered.</summary>
    Discontinued = 3
}
