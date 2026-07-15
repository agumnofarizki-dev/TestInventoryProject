using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Events;

namespace InventoryManagement.Domain.Entities;

/// <summary>
/// Product category. Supports soft delete — deleted categories become invisible
/// but their historical product links are preserved for reporting.
///
/// Business rule (enforced in Application layer):
///   A category with active products cannot be deleted.
/// </summary>
public sealed class Category : SoftDeleteEntity
{
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }

    // ── EF Core constructor ───────────────────────────────────────────────────
    private Category() { }

    public Category(string name, string? description, Guid createdBy, DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));
        Guard.AgainstExceedsLength(name, 100, nameof(name));

        Name = name.Trim();
        Description = description?.Trim();
        SetCreatedAudit(createdBy, timestamp);

        RaiseDomainEvent(new CategoryCreatedEvent(Id, Name));
    }

    public void Update(string name, string? description, Guid updatedBy, DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));
        Guard.AgainstExceedsLength(name, 100, nameof(name));

        Name = name.Trim();
        Description = description?.Trim();
        SetUpdatedAudit(updatedBy, timestamp);

        RaiseDomainEvent(new CategoryUpdatedEvent(Id, Name));
    }

    public override void Delete(Guid deletedBy, DateTime timestamp)
    {
        base.Delete(deletedBy, timestamp);
        RaiseDomainEvent(new CategoryDeletedEvent(Id, Name));
    }
}
