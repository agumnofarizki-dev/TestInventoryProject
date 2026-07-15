using InventoryManagement.Domain.Common;

namespace InventoryManagement.Domain.Interfaces.Services;

/// <summary>
/// Dispatches domain events collected on aggregate roots after a successful
/// SaveChangesAsync call. The implementation (in Infrastructure) iterates
/// over all modified entities, collects their DomainEvents, publishes each
/// via MediatR IPublisher, then calls ClearDomainEvents().
///
/// This interface is in the Domain layer so that aggregate roots can be
/// tested in isolation without a MediatR dependency.
/// </summary>
public interface IDomainEventDispatcher
{
    Task DispatchAndClearEventsAsync(
        IEnumerable<BaseEntity> entities,
        CancellationToken cancellationToken = default);
}
