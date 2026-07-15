using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.Enums;

namespace InventoryManagement.Domain.Interfaces.Repositories;

public interface IInventoryTransactionRepository : IRepository<InventoryTransaction>
{
    Task<PagedResult<InventoryTransaction>> GetPagedAsync(
        Guid? productId,
        TransactionType? type,
        DateTime? from,
        DateTime? to,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Total units stocked in and stocked out per product.
    /// Used by the inventory summary report.
    /// </summary>
    Task<(int TotalIn, int TotalOut)> GetStockSummaryAsync(
        Guid productId,
        DateTime? from,
        DateTime? to,
        CancellationToken cancellationToken = default);
}
