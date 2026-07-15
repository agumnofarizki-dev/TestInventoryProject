using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Enums;

namespace InventoryManagement.Domain.Entities;

/// <summary>
/// Records a single stock movement (in or out).
/// Created exclusively through Product.StockIn / Product.StockOut.
/// The internal constructor enforces this by preventing direct instantiation
/// from the Application or Infrastructure layers.
///
/// ProductSku and ProductName are denormalised columns: they capture the
/// product identity at the moment of the transaction so that reports remain
/// accurate even if a product is renamed or deleted later.
/// </summary>
public sealed class InventoryTransaction : BaseEntity
{
    public Guid ProductId { get; private set; }
    public string ProductSku { get; private set; } = string.Empty;
    public string ProductName { get; private set; } = string.Empty;
    public TransactionType Type { get; private set; }
    public int Quantity { get; private set; }
    public int StockBefore { get; private set; }
    public int StockAfter { get; private set; }
    public string? ReferenceNumber { get; private set; }
    public string? Notes { get; private set; }
    public Guid? SupplierId { get; private set; }
    public DateTime TransactionDate { get; private set; }
    public Guid CreatedBy { get; private set; }

    // ── EF Core constructor ───────────────────────────────────────────────────
    private InventoryTransaction() { }

    // ── Domain constructor (internal: only Product may create transactions) ────
    internal InventoryTransaction(
        Guid productId,
        string productSku,
        string productName,
        TransactionType type,
        int quantity,
        int stockBefore,
        int stockAfter,
        string? referenceNumber,
        string? notes,
        Guid? supplierId,
        DateTime transactionDate,
        Guid createdBy)
    {
        ProductId = productId;
        ProductSku = productSku;
        ProductName = productName;
        Type = type;
        Quantity = quantity;
        StockBefore = stockBefore;
        StockAfter = stockAfter;
        ReferenceNumber = referenceNumber?.Trim();
        Notes = notes?.Trim();
        SupplierId = supplierId;
        TransactionDate = transactionDate;
        CreatedBy = createdBy;
    }
}
