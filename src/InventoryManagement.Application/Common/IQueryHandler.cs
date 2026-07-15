using MediatR;

namespace InventoryManagement.Application.Common;

/// <summary>
/// Handler for a query that returns a value of type <typeparamref name="TResult"/> on success.
///
/// <para>
/// Queries are read-only by contract: a type implementing <see cref="IQuery{TResponse}"/>
/// signals that the operation must not mutate state. <see cref="IQueryHandler{TQuery,TResult}"/>
/// makes that constraint visible at the handler level.
/// </para>
///
/// <para>
/// The handler always returns <c>Result&lt;TResult&gt;</c> — never the raw value — so the
/// API layer can call <c>result.Match(value => Ok(value), error => ...)</c> uniformly
/// across every query, regardless of which entity is being queried.
/// </para>
///
/// <para>
/// Constraining to <c>IQuery&lt;TResult&gt;</c> (rather than raw
/// <c>IRequestHandler&lt;TQuery, Result&lt;TResult&gt;&gt;</c>) prevents a command
/// from being accidentally wired to a query handler and vice-versa.
/// </para>
///
/// <para>
/// Return type conventions by scenario:
/// <list type="bullet">
///   <item>Single resource  — <c>IQueryHandler&lt;GetProductByIdQuery, ProductDto&gt;</c></item>
///   <item>Paged list       — <c>IQueryHandler&lt;GetProductsQuery, PagedResult&lt;ProductDto&gt;&gt;</c></item>
///   <item>Scalar / lookup  — <c>IQueryHandler&lt;GetCategoryNamesQuery, IReadOnlyList&lt;string&gt;&gt;</c></item>
/// </list>
/// In all three cases the MediatR response type is <c>Result&lt;TResult&gt;</c>.
/// </para>
///
/// <para>Usage:
/// <code>
///     public sealed class GetProductByIdHandler
///         : IQueryHandler&lt;GetProductByIdQuery, ProductDto&gt;
///     {
///         public async Task&lt;Result&lt;ProductDto&gt;&gt; Handle(
///             GetProductByIdQuery query, CancellationToken ct)
///         {
///             var product = await _repository.GetByIdAsync(query.Id, ct);
///             if (product is null)
///                 return Error.NotFound("Product.NotFound", $"Product '{query.Id}' was not found.");
///
///             return _mapper.Map&lt;ProductDto&gt;(product);   // implicit Result.Success(dto)
///         }
///     }
/// </code>
/// </para>
/// </summary>
/// <typeparam name="TQuery">
/// The query type. Must implement <see cref="IQuery{TResult}"/>,
/// which extends <c>IRequest&lt;Result&lt;TResult&gt;&gt;</c>.
/// </typeparam>
/// <typeparam name="TResult">The inner value type returned on success.</typeparam>
public interface IQueryHandler<in TQuery, TResult>
    : IRequestHandler<TQuery, Result<TResult>>
    where TQuery : IQuery<TResult>;
