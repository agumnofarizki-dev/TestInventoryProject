using MediatR;

namespace InventoryManagement.Application.Common;

/// <summary>
/// Marker interface for queries that return a value of type <typeparamref name="TResponse"/> on success.
/// The actual MediatR request response is always <see cref="Result{TResponse}"/> so that
/// every query in the system participates in the Railway-Oriented result pipeline and
/// the API layer can call <c>result.Match(...)</c> uniformly.
///
/// <para>
/// Queries are read-only by contract — a type implementing this interface must not
/// mutate state. Pipeline behaviours can enforce this by constraining to <c>IQuery&lt;T&gt;</c>
/// instead of checking at runtime.
/// </para>
///
/// <para>
/// Usage: <c>public sealed record GetProductByIdQuery(Guid Id) : IQuery&lt;ProductDto&gt;;</c><br/>
/// Handler return type: <c>Task&lt;Result&lt;ProductDto&gt;&gt;</c>
/// </para>
/// </summary>
public interface IQuery<TResponse> : IRequest<Result<TResponse>>;
