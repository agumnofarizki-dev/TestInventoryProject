namespace InventoryManagement.Application.Features.Product.GetById;

/// <summary>
/// HTTP input model for the Get Product By Id endpoint.
///
/// <para>
/// The <see cref="Id"/> is bound from the URL path segment in the API layer:
/// <c>GET /api/v1/products/{id}</c>.  No body is expected for a GET request.
/// </para>
///
/// <para>
/// The controller maps this type to <see cref="GetProductByIdQuery"/> and dispatches
/// it through MediatR; the response arrives back as
/// <c>Result&lt;GetProductByIdResponse&gt;</c>.
/// </para>
/// </summary>
public sealed record GetProductByIdRequest(Guid Id);
