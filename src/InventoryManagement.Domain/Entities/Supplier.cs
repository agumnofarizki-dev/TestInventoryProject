using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Events;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.Domain.Entities;

/// <summary>
/// Supplier of products. Supports soft delete.
///
/// Business rule (enforced in Application layer):
///   A supplier with active products cannot be deleted.
/// </summary>
public sealed class Supplier : SoftDeleteEntity
{
    public string Name { get; private set; } = string.Empty;
    public Email Email { get; private set; } = null!;
    public PhoneNumber? Phone { get; private set; }
    public Address? Address { get; private set; }
    public string? ContactPerson { get; private set; }
    public string? Notes { get; private set; }

    // ── EF Core constructor ───────────────────────────────────────────────────
    private Supplier() { }

    public Supplier(
        string name,
        Email email,
        PhoneNumber? phone,
        Address? address,
        string? contactPerson,
        string? notes,
        Guid createdBy,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));
        Guard.AgainstNull(email, nameof(email));

        Name = name.Trim();
        Email = email;
        Phone = phone;
        Address = address;
        ContactPerson = contactPerson?.Trim();
        Notes = notes?.Trim();
        SetCreatedAudit(createdBy, timestamp);

        RaiseDomainEvent(new SupplierCreatedEvent(Id, Name, Email.Value));
    }

    public void Update(
        string name,
        Email email,
        PhoneNumber? phone,
        Address? address,
        string? contactPerson,
        string? notes,
        Guid updatedBy,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));
        Guard.AgainstNull(email, nameof(email));

        Name = name.Trim();
        Email = email;
        Phone = phone;
        Address = address;
        ContactPerson = contactPerson?.Trim();
        Notes = notes?.Trim();
        SetUpdatedAudit(updatedBy, timestamp);

        RaiseDomainEvent(new SupplierUpdatedEvent(Id, Name));
    }

    public override void Delete(Guid deletedBy, DateTime timestamp)
    {
        base.Delete(deletedBy, timestamp);
        RaiseDomainEvent(new SupplierDeletedEvent(Id, Name));
    }
}
