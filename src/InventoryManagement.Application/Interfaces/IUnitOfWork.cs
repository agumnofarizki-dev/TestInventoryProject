namespace InventoryManagement.Application.Interfaces;

/// <summary>
/// Abstracts the unit of work — the ability to persist all pending changes
/// from a single request to the database in one atomic transaction.
///
/// Why this belongs in Application and not Domain:
///   The Domain layer defines repository contracts (what can be stored).
///   The Application layer defines the transaction boundary (when to commit).
///   Infrastructure implements both. Application depends on the abstraction.
///
/// Usage in command handlers:
///   After calling domain methods and adding/updating entities via repositories,
///   the handler calls SaveChangesAsync once. The Infrastructure implementation
///   persists all changes, dispatches domain events via IDomainEventDispatcher,
///   and commits the EF Core transaction in a single round-trip.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Persists all pending changes to the database.
    /// Returns the number of state entries written.
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
