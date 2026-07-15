using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Exceptions;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Supplier.Update;

/// <summary>
/// Handles <see cref="UpdateSupplierCommand"/>.
///
/// <para>
/// <strong>Steps:</strong>
/// <list type="number">
///   <item>Load the supplier — return <c>Error.NotFound</c> when absent.</item>
///   <item>
///     Verify the new name is unique among active suppliers, excluding the
///     current supplier so that submitting the same name is not a conflict.
///   </item>
///   <item>
///     Verify the new email is unique among active suppliers, excluding the
///     current supplier.
///   </item>
///   <item>Call <c>supplier.Update()</c> to apply the changes.</item>
///   <item>Persist and return <see cref="UpdateSupplierResponse"/>.</item>
/// </list>
/// </para>
/// </summary>
public sealed class UpdateSupplierHandler
    : ICommandHandler<UpdateSupplierCommand, UpdateSupplierResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUser          _currentUser;
    private readonly IDateTime             _dateTime;

    public UpdateSupplierHandler(
        IApplicationDbContext context,
        ICurrentUser          currentUser,
        IDateTime             dateTime)
    {
        _context     = context;
        _currentUser = currentUser;
        _dateTime    = dateTime;
    }

    public async Task<Result<UpdateSupplierResponse>> Handle(
        UpdateSupplierCommand command,
        CancellationToken     cancellationToken)
    {
        // ── 1. Load supplier ──────────────────────────────────────────────────
        var supplier = await _context.Suppliers
            .FirstOrDefaultAsync(s => s.Id == command.Id, cancellationToken);

        if (supplier is null)
            return Error.NotFound(
                "Supplier.NotFound",
                $"Supplier '{command.Id}' was not found.");

        var normalisedName = command.Name.Trim();

        // ── 2. Name uniqueness (excluding the current supplier) ───────────────
        var nameTaken = await _context.Suppliers
            .AnyAsync(
                s => s.Id != command.Id &&
                     s.Name.ToLower() == normalisedName.ToLower(),
                cancellationToken);

        if (nameTaken)
            return Error.Conflict(
                "Supplier.DuplicateName",
                $"An active supplier named '{normalisedName}' already exists.");

        // ── 3. Build and validate Email value object ──────────────────────────
        Email email;
        try
        {
            email = Email.Of(command.Email);
        }
        catch (DomainException ex)
        {
            return Error.Validation("Supplier.InvalidEmail", ex.Message);
        }

        // ── 4. Email uniqueness (excluding the current supplier) ──────────────
        var emailTaken = await _context.Suppliers
            .AnyAsync(
                s => s.Id != command.Id && s.Email == email,
                cancellationToken);

        if (emailTaken)
            return Error.Conflict(
                "Supplier.DuplicateEmail",
                $"An active supplier with email '{email.Value}' already exists.");

        // ── 5. Build optional value objects ───────────────────────────────────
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

        // ── 6. Apply domain update ────────────────────────────────────────────
        supplier.Update(
            name:          normalisedName,
            email:         email,
            phone:         phone,
            address:       address,
            contactPerson: command.ContactPerson?.Trim(),
            notes:         command.Notes?.Trim(),
            updatedBy:     _currentUser.UserId!.Value,
            timestamp:     _dateTime.UtcNow);

        // ── 7. Persist ────────────────────────────────────────────────────────
        await _context.SaveChangesAsync(cancellationToken);

        return new UpdateSupplierResponse(supplier.Id, "Supplier updated successfully.");
    }
}
