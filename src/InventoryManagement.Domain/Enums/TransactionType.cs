namespace InventoryManagement.Domain.Enums;

/// <summary>
/// Distinguishes the direction of an inventory movement.
/// Used by InventoryTransaction and its corresponding domain events.
/// </summary>
public enum TransactionType
{
    /// <summary>Stock received — increases CurrentStock.</summary>
    StockIn = 1,

    /// <summary>Stock dispatched — decreases CurrentStock.</summary>
    StockOut = 2
}
