namespace InventoryManagement.Domain.Common;

/// <summary>
/// Adds soft-delete semantics to auditable entities.
/// Physical rows are never deleted; instead the IsDeleted flag is set and
/// a global EF Core query filter (HasQueryFilter) hides soft-deleted rows.
/// Applies to: Category, Supplier, Product.
/// </summary>
public abstract class SoftDeleteEntity : AuditableEntity
{
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public Guid? DeletedBy { get; private set; }

    /// <summary>
    /// Marks the entity as deleted. Also updates the audit trail so UpdatedAt
    /// reflects the deletion time, enabling accurate "last modified" reporting.
    /// </summary>
    public virtual void Delete(Guid deletedBy, DateTime timestamp)
    {
        IsDeleted = true;
        DeletedAt = timestamp;
        DeletedBy = deletedBy;
        SetUpdatedAudit(deletedBy, timestamp);
    }

    /// <summary>
    /// Reverses a soft delete. The entity becomes visible again through
    /// the global query filter.
    /// </summary>
    public void Restore(Guid restoredBy, DateTime timestamp)
    {
        IsDeleted = false;
        DeletedAt = null;
        DeletedBy = null;
        SetUpdatedAudit(restoredBy, timestamp);
    }
}
