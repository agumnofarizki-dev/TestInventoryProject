using MediatR;

namespace InventoryManagement.Application.Common;

/// <summary>
/// Handler for a command that returns no meaningful value — only success or failure.
///
/// <para>
/// Implementing <see cref="ICommandHandler{TCommand}"/> rather than the raw
/// <c>IRequestHandler&lt;TCommand, Result&gt;</c> gives three benefits:
/// <list type="number">
///   <item>Compile-time enforcement that only void commands (implementing <see cref="ICommand"/>)
///   can be dispatched through this contract.</item>
///   <item>Pipeline behaviours that target only mutations (e.g., a transaction behaviour)
///   can constrain to <c>ICommand</c> instead of checking at runtime.</item>
///   <item>Consistent, discoverable naming — every void-command handler in the
///   project implements this interface.</item>
/// </list>
/// </para>
///
/// <para>Usage:
/// <code>
///     public sealed class DeleteProductHandler : ICommandHandler&lt;DeleteProductCommand&gt;
///     {
///         public async Task&lt;Result&gt; Handle(DeleteProductCommand command, CancellationToken ct)
///         {
///             // ... domain logic ...
///             return Result.Success();
///             // or: return Error.NotFound("Product.NotFound", $"Product '{command.Id}' not found.");
///         }
///     }
/// </code>
/// </para>
/// </summary>
/// <typeparam name="TCommand">
/// The command type. Must implement <see cref="ICommand"/>,
/// which extends <c>IRequest&lt;Result&gt;</c>.
/// </typeparam>
public interface ICommandHandler<in TCommand>
    : IRequestHandler<TCommand, Result>
    where TCommand : ICommand;

/// <summary>
/// Handler for a command that returns a value of type <typeparamref name="TResult"/> on success.
///
/// <para>
/// The handler always returns <c>Result&lt;TResult&gt;</c> — never the raw value — so the
/// API layer can call <c>result.Match(value => Ok(value), error => ...)</c> uniformly
/// regardless of which command was executed.
/// </para>
///
/// <para>
/// Common <typeparamref name="TResult"/> values:
/// <list type="bullet">
///   <item><c>Guid</c> — the identifier of the newly-created entity.</item>
///   <item><c>TDto</c> — a DTO of the updated aggregate's new state.</item>
/// </list>
/// </para>
///
/// <para>Usage:
/// <code>
///     public sealed class CreateProductHandler : ICommandHandler&lt;CreateProductCommand, Guid&gt;
///     {
///         public async Task&lt;Result&lt;Guid&gt;&gt; Handle(CreateProductCommand command, CancellationToken ct)
///         {
///             // ... create + persist product ...
///             return product.Id;                                   // implicit success
///             // or: return Error.Conflict("Product.DuplicateSku", $"SKU '{command.Sku}' exists.");
///         }
///     }
/// </code>
/// </para>
/// </summary>
/// <typeparam name="TCommand">
/// The command type. Must implement <see cref="ICommand{TResult}"/>,
/// which extends <c>IRequest&lt;Result&lt;TResult&gt;&gt;</c>.
/// </typeparam>
/// <typeparam name="TResult">The inner value type returned on success.</typeparam>
public interface ICommandHandler<in TCommand, TResult>
    : IRequestHandler<TCommand, Result<TResult>>
    where TCommand : ICommand<TResult>;
