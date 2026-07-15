using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Product.Create;

/// <summary>
/// MediatR command for the Create Product use case.
///
/// <para>
/// Implements <see cref="ICommand{CreateProductResponse}"/> so the handler returns
/// <c>Result&lt;CreateProductResponse&gt;</c> carrying the new product's identifier
/// on success. Implements <see cref="IAuthorizedRequest"/> so
/// <c>AuthorizationBehavior</c> rejects the request when no authenticated user is
/// present before this command reaches the handler.
/// </para>
///
/// <para>
/// Monetary amounts travel as plain <c>decimal</c> values. The handler converts them
/// to <c>Money</c> value objects via AutoMapper's <c>CreateProductTypeConverter</c>
/// before passing them to the domain constructor.
/// SKU is normalised to upper-case by <c>Sku.Of()</c>.
/// </para>
/// </summary>
public sealed record CreateProductCommand(
    /// <summary>Display name. Required. Max 200 characters.</summary>
    string Name,

    /// <summary>Optional long description. Max 1 000 characters.</summary>
    string? Description,

    /// <summary>Stock-Keeping Unit. Must be unique across active products.</summary>
    string Sku,

    /// <summary>Optional barcode. Must be unique when provided.</summary>
    string? Barcode,

    /// <summary>Selling price (non-negative, &gt;= CostPrice).</summary>
    decimal Price,

    /// <summary>Optional cost / purchase price (non-negative).</summary>
    decimal? CostPrice,

    /// <summary>Opening stock quantity. Must be 0.</summary>
    int InitialStock,

    /// <summary>Low-stock alert threshold. Must be &gt;= 0.</summary>
    int LowStockThreshold,

    /// <summary>Id of an existing category.</summary>
    Guid CategoryId,

    /// <summary>Id of an existing supplier, or <c>null</c>.</summary>
    Guid? SupplierId
) : ICommand<CreateProductResponse>, IAuthorizedRequest;
