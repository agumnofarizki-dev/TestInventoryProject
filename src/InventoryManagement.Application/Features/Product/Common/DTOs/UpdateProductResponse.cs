namespace InventoryManagement.Application.Features.Product.Common.Dtos;

/// <summary>
/// Response body for a successful <c>PUT /products/{id}</c>.
///
/// <para>
/// <strong>Why this DTO exists:</strong><br/>
/// Returning a minimal confirmation (identifier + updated name + timestamp)
/// immediately confirms what changed without requiring a follow-up GET.  This is
/// a pragmatic middle ground between:
/// </para>
///
/// <list type="bullet">
///   <item>
///     <em>204 No Content</em> — forces an extra round-trip if the client needs
///     to display the updated values.
///   </item>
///   <item>
///     <em>Full <see cref="ProductDetailDto"/></em> — returns a large payload even
///     when the client only needs confirmation.
///   </item>
/// </list>
///
/// <para>
/// <see cref="UpdatedAt"/> is included so the client can update its local
/// optimistic-concurrency token without re-fetching the full resource.
/// </para>
/// </summary>
/// <param name="Id">Identifier of the updated product.</param>
/// <param name="Name">Name after the update (confirms the new value).</param>
/// <param name="UpdatedAt">UTC timestamp of the update.</param>
public sealed record UpdateProductResponse(
    Guid     Id,
    string   Name,
    DateTime UpdatedAt
);
