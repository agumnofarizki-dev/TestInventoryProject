using MediatR;

namespace InventoryManagement.Application.Common;

/// <summary>
/// Marker interface for commands that produce a value of type <typeparamref name="TResponse"/> on success.
/// The actual MediatR request response is always <see cref="Result{TResponse}"/> so that
/// every command in the system participates in the Railway-Oriented result pipeline and
/// the API layer can call <c>result.Match(...)</c> uniformly.
///
/// <para>
/// Usage: <c>public sealed record CreateProductCommand(...) : ICommand&lt;Guid&gt;;</c><br/>
/// Handler return type: <c>Task&lt;Result&lt;Guid&gt;&gt;</c>
/// </para>
/// </summary>
public interface ICommand<TResponse> : IRequest<Result<TResponse>>;

/// <summary>
/// Marker interface for commands that return no meaningful value.
/// Produces <see cref="Result"/> so callers can inspect success / failure
/// without an out-of-band exception for expected business failures.
/// </summary>
public interface ICommand : IRequest<Result>;
