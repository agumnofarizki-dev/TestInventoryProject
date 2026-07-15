using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Product.Update;

/// <summary>
/// MediatR command for the Update Product use case.
///
/// <para>
/// Implements <see cref="ICommand{UpdateProductResponse}"/> so the handler
/// participates in the Railway-Oriented pipeline and the controller calls
/// <c>result.Match(onSuccess, onFailure)</c> uniformly.
/// Implements <see cref="IAuthorizedRequest"/> so <c>AuthorizationBehavior</c>
/// rejects the request when no authenticated session exists.
/// </para>
///
/// <para>
/// <strong>No business logic here.</strong>
/// This record is a pure data carrier — a named, typed representation of the
/// client's intent.  All invariant enforcement, existence checks, and domain
/// mutations live exclusively in <see cref="UpdateProductHandler"/>.
/// </para>
///
/// <para>
/// <strong>Monetary representation:</strong>
/// Prices travel as plain <c>decimal</c> values and are converted to
/// <c>Money</c> value objects inside the handler, keeping this record free of
/// domain types and serialisation-friendly by design.
/// </para>
///
/// <para>
/// <strong>SKU note:</strong>
/// <see cref="Sku"/> is included so the handler can verify the caller is not
/// attempting to change a field that is immutable after creation.  If the
/// supplied SKU differs from the stored value, the handler returns
/// <c>Error.Conflict</c> before touching any other state.
/// </para>
/// </summary>
public sealed record UpdateProductCommand(
    /// <summary>Identifier of the product to update.</summary>
    Guid Id,

    /// <summary>New display name. Required. Max 200 characters.</summary>
    string Name,

    /// <summary>New description. Nullable — pass <c>null</c> to clear.</summary>
    string? Description,

    /// <summary>
    /// SKU submitted for immutability verification.
    /// The handler rejects any value that differs from the stored SKU.
    /// </summary>
    string Sku,

    /// <summary>New barcode. Nullable — pass <c>null</c> to clear.</summary>
    string? Barcode,

    /// <summary>New selling price. Non-negative and &gt;= <see cref="PurchasePrice"/>.</summary>
    decimal SellingPrice,

    /// <summary>New purchase / cost price. Non-negative when provided.</summary>
    decimal? PurchasePrice,

    /// <summary>New low-stock threshold. Non-negative integer.</summary>
    int MinimumStock,

    /// <summary>Id of the category to assign.</summary>
    Guid CategoryId,

    /// <summary>Id of the supplier to assign, or <c>null</c>.</summary>
    Guid? SupplierId,

    /// <summary>
    /// New lifecycle status as a string: <c>"Active"</c>, <c>"Inactive"</c>,
    /// or <c>"Discontinued"</c>.  The handler parses this to
    /// <c>ProductStatus</c> after input validation.
    /// </summary>
    string Status
) : ICommand<UpdateProductResponse>, IAuthorizedRequest;
