namespace InventoryManagement.Application.Features.Product.Common.Dtos;

/// <summary>
/// Request body for <c>PUT /products/{id}</c>.
///
/// <para>
/// <strong>Why this DTO exists:</strong><br/>
/// The update contract deliberately differs from <see cref="CreateProductRequest"/>
/// in two important ways that justify a separate type:
/// </para>
///
/// <list type="number">
///   <item>
///     <strong>SKU is absent.</strong>
///     The domain treats SKU as immutable after creation — changing it would
///     invalidate historical transaction records.  Omitting it from this DTO
///     makes the constraint explicit at the API boundary: there is no field to
///     send, so no confusion about whether it can be changed.
///   </item>
///   <item>
///     <strong>InitialStock is absent.</strong>
///     Stock adjustments are performed through dedicated stock-in / stock-out
///     endpoints that record an <c>InventoryTransaction</c>.  Allowing direct
///     stock edits via a product update would bypass the audit trail.
///   </item>
/// </list>
/// </summary>
public sealed record UpdateProductRequest(
    /// <summary>Updated display name. Required. Max 200 characters.</summary>
    string Name,

    /// <summary>Updated description. Max 1 000 characters when provided.</summary>
    string? Description,

    /// <summary>Updated barcode. Max 100 characters when provided.</summary>
    string? Barcode,

    /// <summary>Updated selling price. Must be &gt;= 0.</summary>
    decimal Price,

    /// <summary>Updated cost / purchase price. Must be &gt;= 0 when provided.</summary>
    decimal? CostPrice,

    /// <summary>Updated low-stock threshold. Must be &gt;= 0.</summary>
    int LowStockThreshold,

    /// <summary>Updated category assignment.</summary>
    Guid CategoryId,

    /// <summary>Updated supplier assignment. Pass <c>null</c> to remove the supplier.</summary>
    Guid? SupplierId
);
