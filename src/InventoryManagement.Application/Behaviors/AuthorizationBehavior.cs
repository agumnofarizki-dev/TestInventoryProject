using InventoryManagement.Application.Common;
using InventoryManagement.Application.Exceptions;
using InventoryManagement.Application.Interfaces;
using MediatR;

namespace InventoryManagement.Application.Behaviors;

/// <summary>
/// MediatR pipeline behaviour that enforces authentication for any request
/// that implements <see cref="IAuthorizedRequest"/>.
///
/// <para>
/// Pipeline position:
///   UnhandledExceptionBehavior → LoggingBehavior → PerformanceBehavior
///   → AuthorizationBehavior → ValidationBehavior → Handler
/// </para>
///
/// <para>
/// <strong>Opt-in model:</strong> requests that do <em>not</em> implement
/// <see cref="IAuthorizedRequest"/> pass through this behavior with zero
/// overhead, making anonymous access the explicit default. A command or
/// query opts into authorization by additionally implementing
/// <see cref="IAuthorizedRequest"/>:
/// <code>
///     public sealed record CreateProductCommand(...) : ICommand&lt;Guid&gt;, IAuthorizedRequest;
/// </code>
/// </para>
///
/// <para>
/// <strong>What is checked:</strong>
/// <list type="bullet">
///   <item>
///     <see cref="ICurrentUser.IsAuthenticated"/> — throws
///     <see cref="UnauthorizedException"/> when no valid identity is present.
///   </item>
/// </list>
/// Fine-grained role or resource-level checks belong in the handler or in a
/// dedicated domain authorization service, not in this behavior.
/// </para>
/// </summary>
public sealed class AuthorizationBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ICurrentUser _currentUser;

    public AuthorizationBehavior(ICurrentUser currentUser)
        => _currentUser = currentUser;

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        // Short-circuit: requests that do not opt into authorization pass through.
        if (request is not IAuthorizedRequest)
            return await next(cancellationToken);

        if (!_currentUser.IsAuthenticated)
            throw new UnauthorizedException(
                "You must be authenticated to perform this action.");

        return await next(cancellationToken);
    }
}
