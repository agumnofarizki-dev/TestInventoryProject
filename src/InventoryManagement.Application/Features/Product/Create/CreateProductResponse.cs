namespace InventoryManagement.Application.Features.Product.Create;

/// <summary>
/// Returned by <see cref="CreateProductHandler"/> on success.
///
/// <para>
/// Follows the REST convention for POST: return the minimal information needed to
/// locate the new resource. The controller uses <see cref="Id"/> to build the
/// <c>Location: /api/v1/products/{id}</c> response header (RFC 9110 §9.3.3) and
/// passes the whole record as the response body so the client has the id immediately
/// without a subsequent GET.
/// </para>
/// </summary>
/// <param name="Id">The identifier of the newly created product.</param>
public sealed record CreateProductResponse(Guid Id);
