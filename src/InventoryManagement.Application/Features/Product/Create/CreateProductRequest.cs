namespace InventoryManagement.Application.Features.Product.Create;

/// <summary>
/// HTTP request body for <c>POST /api/v1/products</c>.
///
/// <para>
/// Kept separate from <see cref="CreateProductCommand"/> so the API contract can
/// evolve independently of the application use-case (e.g. adding an idempotency key
/// or renaming a JSON property without touching the MediatR contract).
/// </para>
///
/// <para>
/// Immutable record — the payload is bound once by model-binding, validated, then
/// discarded after the handler completes. There is no reason to mutate it.
/// </para>
/// </summary>
public sealed record CreateProductRequest(
    /// <summary>Display name. Required. Max 200 characters.</summary>
    string Name,

    /// <summary>Optional long description. Max 1 000 characters.</summary>
    string? Description,

    /// <summary>Stock-Keeping Unit. Letters, digits, hyphens and underscores only. Max 50 characters.</summary>
    string Sku,

    /// <summary>Optional barcode (EAN-13, UPC-A, QR, etc.). Max 100 characters.</summary>
    string? Barcode,

    /// <summary>Selling price. Must be &gt;= 0 and &gt;= <see cref="CostPrice"/>.</summary>
    decimal Price,

    /// <summary>Cost / purchase price. Must be &gt;= 0 when provided.</summary>
    decimal? CostPrice,

    /// <summary>Opening stock quantity. Must be 0 — stock is managed via inventory transactions.</summary>
    int InitialStock,

    /// <summary>Stock level that triggers a low-stock alert. Must be &gt;= 0.</summary>
    int LowStockThreshold,

    /// <summary>Id of the category this product belongs to. Must exist.</summary>
    Guid CategoryId,

    /// <summary>Optional id of the preferred supplier. Must exist when provided.</summary>
    Guid? SupplierId
);
