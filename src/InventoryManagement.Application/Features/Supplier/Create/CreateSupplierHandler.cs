using InventoryManagement.Application.Common;
using InventoryManagement.Application.Common.Observability;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Exceptions;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Supplier.Create;

/// <summary>
/// Handles <see cref="CreateSupplierCommand"/>.
///
/// <para>
/// <strong>Steps:</strong>
/// <list type="number">
///   <item>Verify the name is unique among active suppliers (case-insensitive).</item>
///   <item>Verify the email is unique among active suppliers (case-insensitive).</item>
///   <item>Construct the <see cref="Domain.Entities.Supplier"/> aggregate.</item>
///   <item>Persist and return <see cref="CreateSupplierResponse"/> with the new id.</item>
/// </list>
/// </para>
/// </summary>
public sealed class CreateSupplierHandler
    : ICommandHandler<CreateSupplierCommand, CreateSupplierResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUser          _currentUser;
    private readonly IDateTime             _dateTime;

    public CreateSupplierHandler(
        IApplicationDbContext context,
        ICurrentUser          currentUser,
        IDateTime             dateTime)
    {
        _context     = context;
        _currentUser = currentUser;
        _dateTime    = dateTime;
    }

    public async Task<Result<CreateSupplierResponse>> Handle(
        CreateSupplierCommand command,
        CancellationToken     cancellationToken)
    {
        var normalisedName = command.Name.Trim();

        // ── 1. Name must be unique among active suppliers ─────────────────────
        var nameTaken = await _context.Suppliers
            .AnyAsync(
                s => s.Name.ToLower() == normalisedName.ToLower(),
                cancellationToken);

        if (nameTaken)
            return Error.Conflict(
                "Supplier.DuplicateName",
                $"An active supplier named '{normalisedName}' already exists.");

        // ── 2. Email must be unique among active suppliers ────────────────────
        Email email;
        try
        {
            email = Email.Of(command.Email);
        }
        catch (DomainException ex)
        {
            return Error.Validation("Supplier.InvalidEmail", ex.Message);
        }

        var emailTaken = await _context.Suppliers
            .AnyAsync(
                s => s.Email == email,
                cancellationToken);

        if (emailTaken)
            return Error.Conflict(
                "Supplier.DuplicateEmail",
                $"An active supplier with email '{email.Value}' already exists.");

        // ── 3. Build optional value objects ───────────────────────────────────
        PhoneNumber? phone = null;
        if (command.Phone is not null)
        {
            try { phone = PhoneNumber.Of(command.Phone); }
            catch (DomainException ex)
            {
                return Error.Validation("Supplier.InvalidPhone", ex.Message);
            }
        }

        Address? address = null;
        if (command.AddressStreet is not null)
        {
            try
            {
                address = Address.Of(
                    command.AddressStreet,
                    command.AddressCity,
                    command.AddressState,
                    command.AddressPostalCode,
                    command.AddressCountry);
            }
            catch (DomainException ex)
            {
                return Error.Validation("Supplier.InvalidAddress", ex.Message);
            }
        }

        // ── 4. Construct aggregate ────────────────────────────────────────────
        var supplier = new Domain.Entities.Supplier(
            name:          normalisedName,
            email:         email,
            phone:         phone,
            address:       address,
            contactPerson: command.ContactPerson?.Trim(),
            notes:         command.Notes?.Trim(),
            createdBy:     _currentUser.UserId!.Value,
            timestamp:     _dateTime.UtcNow);

        // ── 5. Persist ────────────────────────────────────────────────────────
        _context.Suppliers.Add(supplier);
        await _context.SaveChangesAsync(cancellationToken);

        AppMetrics.SuppliersCreated.Add(1);
        return new CreateSupplierResponse(supplier.Id);
    }
}
