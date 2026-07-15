using FluentValidation;
using InventoryManagement.Application.Common;
using MediatR;

namespace InventoryManagement.Application.Behaviors;

/// <summary>
/// MediatR pipeline behaviour that runs all registered
/// <see cref="IValidator{T}"/> instances for the incoming request
/// before the handler executes.
///
/// <para>
/// Pipeline position:
///   UnhandledExceptionBehavior → LoggingBehavior → PerformanceBehavior
///   → AuthorizationBehavior → ValidationBehavior → Handler
/// </para>
///
/// <para>
/// <strong>Result Pattern integration</strong><br/>
/// When <typeparamref name="TResponse"/> is <see cref="Result"/> or
/// <see cref="Result{T}"/> (i.e., the request is a CQRS command or query
/// defined with <see cref="ICommand"/>, <see cref="ICommand{TResponse}"/>,
/// or <see cref="IQuery{TResponse}"/>), validation failures are returned as a
/// failed <see cref="Result"/> carrying a <see cref="ValidationError"/>
/// — no exception is thrown. The caller can inspect the failure via
/// <c>result.IsFailure</c> or <c>result.Match(...)</c>.
/// </para>
///
/// <para>
/// <strong>Fallback (non-Result responses)</strong><br/>
/// If <typeparamref name="TResponse"/> does not derive from <see cref="Result"/>
/// (i.e., the request bypasses the standard CQRS contracts), a
/// <see cref="Exceptions.ValidationException"/> is thrown so the API
/// exception-handling middleware can map it to HTTP 422.
/// </para>
///
/// <para>
/// If no validators are registered for a request type, the behaviour
/// short-circuits immediately with zero overhead.
/// </para>
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly IEnumerable<IValidator<TRequest>> _validators;

    public ValidationBehavior(IEnumerable<IValidator<TRequest>> validators)
        => _validators = validators;

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!_validators.Any())
            return await next(cancellationToken);

        var context = new ValidationContext<TRequest>(request);

        // Run all validators concurrently; collect every individual failure.
        var validationResults = await Task.WhenAll(
            _validators.Select(v => v.ValidateAsync(context, cancellationToken)));

        var failures = validationResults
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .ToList();

        if (failures.Count == 0)
            return await next(cancellationToken);

        // ── Result Pattern integration ─────────────────────────────────────
        // Build a typed ValidationError from the FluentValidation failures
        // and return a failed Result rather than throwing, keeping the
        // Command → Result → API pipeline exception-free for expected failures.

        var validationError = ValidationError.From(failures);

        // ICommand  →  TResponse = Result
        if (typeof(TResponse) == typeof(Result))
            return (TResponse)(object)Result.Failure(validationError);

        // ICommand<T> / IQuery<T>  →  TResponse = Result<T>
        if (typeof(TResponse).IsGenericType &&
            typeof(TResponse).GetGenericTypeDefinition() == typeof(Result<>))
        {
            var innerType = typeof(TResponse).GetGenericArguments()[0];

            // Invoke Result.Failure<T>(Error error) via reflection.
            var failureMethod = typeof(Result)
                .GetMethod(
                    nameof(Result.Failure),
                    genericParameterCount: 1,
                    types: [typeof(Error)])!
                .MakeGenericMethod(innerType);

            return (TResponse)failureMethod.Invoke(null, [validationError])!;
        }

        // ── Fallback ───────────────────────────────────────────────────────
        // TResponse is not Result-based (request bypasses CQRS contracts).
        // Throw so the API exception-handling middleware maps it to HTTP 422.
        throw new Exceptions.ValidationException(failures);
    }
}
