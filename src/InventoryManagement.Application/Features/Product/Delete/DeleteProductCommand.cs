using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Product.Delete;

/// <summary>
/// MediatR command for the Delete Product use case.
///
/// <para>
/// Implements <see cref="ICommand{DeleteProductResponse}"/> so the handler
/// participates in the Railway-Oriented pipeline and the controller calls
/// <c>result.Match(onSuccess, onFailure)</c> uniformly.
/// Implements <see cref="IAuthorizedRequest"/> so <c>AuthorizationBehavior</c>
/// rejects the request when no authenticated session exists — anonymous callers
/// must never be able to delete catalogue items.
/// </para>
///
/// <para>
/// <strong>No business logic here.</strong>
/// This record is a pure data carrier.  All invariant checks (product existence,
/// idempotent-delete guard) and domain mutations live exclusively in
/// <see cref="DeleteProductHandler"/>.
/// </para>
///
/// <para>
/// <strong>Why only <c>Id</c>?</strong>
/// A DELETE request is fully described by the target resource identifier.
/// The handler resolves everything else (the entity, audit context, timestamp)
/// from infrastructure services and the database — no additional caller-supplied
/// data is needed or trusted.
/// </para>
/// </summary>
public sealed record DeleteProductCommand(
    /// <summary>Identifier of the product to soft-delete.</summary>
    Guid Id
) : ICommand<DeleteProductResponse>, IAuthorizedRequest;
