namespace InventoryManagement.Application.Features.Product.Update;

/// <summary>
/// HTTP input model for the Update Product endpoint.
///
/// <para>
/// Bound from the request body: <c>PUT /api/v1/products/{id}</c>.
/// The <c>id</c> route value is supplied separately by the controller and merged
/// into <see cref="UpdateProductCommand"/> — it is not part of this record so
/// the client does not repeat the identifier inside the body.
/// </para>
///
/// <para>
/// <strong>Editable fields (mirrors <c>Product.Update()</c> signature):</strong>
/// <list type="bullet">
///   <item><see cref="Name"/>             — display name.</item>
///   <item><see cref="Description"/>      — long description, optional.</item>
///   <item><see cref="Sku"/>              — submitted for server-side uniqueness verification;
///                                          SKU is immutable after creation so the handler
///                                          rejects any attempt to change it.</item>
///   <item><see cref="Barcode"/>          — optional; must stay unique when provided.</item>
///   <item><see cref="SellingPrice"/>     — non-negative; must be &gt;= <see cref="PurchasePrice"/>.</item>
///   <item><see cref="PurchasePrice"/>    — non-negative cost price, optional.</item>
///   <item><see cref="MinimumStock"/>     — low-stock alert threshold.</item>
///   <item><see cref="CategoryId"/>       — must reference an existing active category.</item>
///   <item><see cref="SupplierId"/>       — optional; must reference an existing active supplier.</item>
///   <item><see cref="Status"/>           — one of "Active", "Inactive", "Discontinued".</item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Non-editable fields (not present in this record):</strong>
/// <list type="bullet">
///   <item><c>CurrentStock</c> — mutated only via StockIn / StockOut use cases.</item>
///   <item><c>CreatedAt / CreatedBy</c> — set once at creation; immutable thereafter.</item>
///   <item><c>UpdatedAt / UpdatedBy</c> — set by the handler via <c>ICurrentUser</c> / <c>IDateTime</c>.</item>
/// </list>
/// </para>
/// </summary>
public sealed record UpdateProductRequest(
    /// <summary>Display name. Required. Max 200 characters.</summary>
    string Name,

    /// <summary>
    /// Optional long description.  When supplied it must be non-empty and at
    /// most 1 000 characters.  Pass <c>null</c> to clear a previously-set description.
    /// </summary>
    string? Description,

    /// <summary>
    /// Current SKU of the product.  Submitted so the server can verify it has
    /// not changed — SKU is immutable after creation.  Any request that provides
    /// a different SKU is rejected with a conflict error.
    /// </summary>
    string Sku,

    /// <summary>
    /// Optional barcode (EAN-13, UPC-A, QR, etc.).  Must be globally unique among
    /// active products when provided.  Pass <c>null</c> to clear a previously-set barcode.
    /// </summary>
    string? Barcode,

    /// <summary>Selling price. Non-negative. Must be &gt;= <see cref="PurchasePrice"/>.</summary>
    decimal SellingPrice,

    /// <summary>Purchase / cost price. Non-negative when provided. Optional.</summary>
    decimal? PurchasePrice,

    /// <summary>Low-stock alert threshold. Non-negative integer.</summary>
    int MinimumStock,

    /// <summary>Id of the category this product belongs to.</summary>
    Guid CategoryId,

    /// <summary>Id of the supplier, or <c>null</c> when no supplier is associated.</summary>
    Guid? SupplierId,

    /// <summary>
    /// Lifecycle status. One of <c>"Active"</c>, <c>"Inactive"</c>,
    /// <c>"Discontinued"</c> (case-sensitive).
    /// </summary>
    string Status
);
