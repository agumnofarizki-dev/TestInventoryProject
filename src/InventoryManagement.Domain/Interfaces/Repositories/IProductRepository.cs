using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.Enums;

namespace InventoryManagement.Domain.Interfaces.Repositories;

/// <summary>
/// Product-specific query contract.
/// Products are the central aggregate of the system, so this interface
/// is more extensive than the others.
/// </summary>
public interface IProductRepository : IRepository<Product>
{
    Task<Product?> GetBySkuAsync(string sku, CancellationToken cancellationToken = default);

    Task<Product?> GetByBarcodeAsync(string barcode, CancellationToken cancellationToken = default);

    Task<bool> IsSkuTakenAsync(string sku, Guid? excludeProductId = null, CancellationToken cancellationToken = default);

    Task<bool> IsBarcodeTakenAsync(string barcode, Guid? excludeProductId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads a product with its images. Used by queries that render the detail page.
    /// </summary>
    Task<Product?> GetByIdWithImagesAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PagedResult<Product>> GetPagedAsync(
        string? searchTerm,
        Guid? categoryId,
        Guid? supplierId,
        ProductStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns products whose CurrentStock is at or below their LowStockThreshold.
    /// Used by the low-stock dashboard widget.
    /// </summary>
    Task<IReadOnlyList<Product>> GetLowStockProductsAsync(CancellationToken cancellationToken = default);
}
