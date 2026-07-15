namespace InventoryManagement.Application.Features.Dashboard.GetSummary;

/// <summary>
/// Aggregated dashboard summary returned by <see cref="GetSummaryHandler"/>.
/// All values reflect the current state of non-deleted records.
/// </summary>
/// <param name="TotalProducts">Count of non-deleted products.</param>
/// <param name="TotalCategories">Count of non-deleted categories.</param>
/// <param name="TotalSuppliers">Count of non-deleted suppliers.</param>
/// <param name="CurrentInventoryQuantity">Sum of <c>CurrentStock</c> across all non-deleted products.</param>
/// <param name="LowStockCount">Count of products where <c>CurrentStock &lt;= LowStockThreshold</c>.</param>
public sealed record GetSummaryResponse(
    int TotalProducts,
    int TotalCategories,
    int TotalSuppliers,
    int CurrentInventoryQuantity,
    int LowStockCount);
