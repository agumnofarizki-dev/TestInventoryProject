namespace InventoryManagement.Domain.Common;

/// <summary>
/// Adds the four standard audit columns to entities that have a meaningful
/// creation and modification history. Values are set by the Application layer
/// via ICurrentUserService and IDateTimeService — never by database triggers.
/// </summary>
public abstract class AuditableEntity : BaseEntity
{
    public DateTime CreatedAt { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public Guid UpdatedBy { get; private set; }

    /// <summary>
    /// Called once from the entity's public constructor.
    /// Sets all four audit fields to the same initial timestamp.
    /// </summary>
    protected void SetCreatedAudit(Guid userId, DateTime timestamp)
    {
        CreatedAt = timestamp;
        CreatedBy = userId;
        UpdatedAt = timestamp;
        UpdatedBy = userId;
    }

    /// <summary>
    /// Called from every method that mutates the entity's state.
    /// Only UpdatedAt and UpdatedBy are modified — CreatedAt/CreatedBy are immutable.
    /// </summary>
    protected void SetUpdatedAudit(Guid userId, DateTime timestamp)
    {
        UpdatedAt = timestamp;
        UpdatedBy = userId;
    }
}
