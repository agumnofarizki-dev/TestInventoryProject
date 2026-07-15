using MediatR;
using Microsoft.Extensions.Logging;

namespace InventoryManagement.Application.Behaviors;

/// <summary>
/// MediatR pipeline behaviour that catches any exception not already handled
/// by an inner behavior or the handler itself, logs it at
/// <c>LogLevel.Error</c>, and rethrows so the API exception-handling
/// middleware can map it to an appropriate HTTP response.
///
/// <para>
/// Pipeline position (outermost of all behaviors):
///   UnhandledExceptionBehavior → LoggingBehavior → PerformanceBehavior
///   → AuthorizationBehavior → ValidationBehavior → Handler
/// </para>
///
/// <para>
/// <strong>What this behavior catches:</strong> any <see cref="Exception"/>
/// that escapes the inner pipeline — typically an unhandled infrastructure
/// error (database timeout, serialisation fault, etc.) or a programming
/// mistake in a handler that throws instead of returning a failed
/// <see cref="Common.Result"/>.
/// </para>
///
/// <para>
/// <strong>What this behavior does NOT suppress:</strong>
/// <list type="bullet">
///   <item>
///     <see cref="Exceptions.ApplicationException"/> subtypes
///     (<see cref="Exceptions.NotFoundException"/>,
///     <see cref="Exceptions.ValidationException"/>,
///     <see cref="Exceptions.ConflictException"/>,
///     <see cref="Exceptions.ForbiddenException"/>,
///     <see cref="Exceptions.UnauthorizedException"/>) —
///     these are expected domain failures and are not logged as errors here.
///     They are still rethrown for the middleware to handle.
///   </item>
/// </list>
/// </para>
/// </summary>
public sealed class UnhandledExceptionBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ILogger<UnhandledExceptionBehavior<TRequest, TResponse>> _logger;

    public UnhandledExceptionBehavior(
        ILogger<UnhandledExceptionBehavior<TRequest, TResponse>> logger)
        => _logger = logger;

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        try
        {
            return await next(cancellationToken);
        }
        catch (Exceptions.ApplicationException)
        {
            // Expected domain failures — validation, not-found, conflict, etc.
            // Do not log as errors; let the middleware handle the HTTP mapping.
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Unhandled exception for request {RequestName}: {Message}",
                typeof(TRequest).Name,
                ex.Message);

            throw;
        }
    }
}
