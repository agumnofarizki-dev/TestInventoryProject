namespace InventoryManagement.Application.Common;

/// <summary>
/// Marker interface that opts a command or query into the
/// <c>AuthorizationBehavior</c> pipeline check.
///
/// <para>
/// Requests that implement this interface will be intercepted by
/// <see cref="Behaviors.AuthorizationBehavior{TRequest,TResponse}"/> before
/// the handler executes. The behavior verifies that a valid, authenticated
/// identity is present; if not, an
/// <see cref="Exceptions.UnauthorizedException"/> is thrown.
/// </para>
///
/// <para>
/// Requests that do NOT implement this interface are allowed through the
/// authorization behavior with zero overhead — anonymous access is the
/// default, and authorization is explicitly opted into.
/// </para>
///
/// <para>
/// Usage:
/// <code>
///     // This command requires an authenticated user.
///     public sealed record CreateProductCommand(...) : ICommand&lt;Guid&gt;, IAuthorizedRequest;
///
///     // This query is publicly accessible (no marker needed).
///     public sealed record GetPublicProductsQuery(...) : IQuery&lt;PagedResult&lt;ProductDto&gt;&gt;;
/// </code>
/// </para>
/// </summary>
public interface IAuthorizedRequest;
