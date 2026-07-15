using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Category.Update;

/// <summary>
/// Handles <see cref="UpdateCategoryCommand"/>.
///
/// <para>
/// <strong>Steps:</strong>
/// <list type="number">
///   <item>Load the category — return <c>Error.NotFound</c> when absent.</item>
///   <item>
///     Verify the new name is unique among active categories, excluding the
///     current category so that submitting the same name is not a conflict.
///   </item>
///   <item>Call <c>category.Update()</c> to apply the changes.</item>
///   <item>Persist and return <see cref="UpdateCategoryResponse"/>.</item>
/// </list>
/// </para>
/// </summary>
public sealed class UpdateCategoryHandler
    : ICommandHandler<UpdateCategoryCommand, UpdateCategoryResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUser          _currentUser;
    private readonly IDateTime             _dateTime;

    public UpdateCategoryHandler(
        IApplicationDbContext context,
        ICurrentUser          currentUser,
        IDateTime             dateTime)
    {
        _context     = context;
        _currentUser = currentUser;
        _dateTime    = dateTime;
    }

    public async Task<Result<UpdateCategoryResponse>> Handle(
        UpdateCategoryCommand command,
        CancellationToken     cancellationToken)
    {
        // ── 1. Load category ──────────────────────────────────────────────────
        var category = await _context.Categories
            .FirstOrDefaultAsync(c => c.Id == command.Id, cancellationToken);

        if (category is null)
            return Error.NotFound(
                "Category.NotFound",
                $"Category '{command.Id}' was not found.");

        // ── 2. Name uniqueness (excluding the current category) ───────────────
        var normalisedName = command.Name.Trim();

        var nameTaken = await _context.Categories
            .AnyAsync(
                c => c.Id != command.Id &&
                     c.Name.ToLower() == normalisedName.ToLower(),
                cancellationToken);

        if (nameTaken)
            return Error.Conflict(
                "Category.DuplicateName",
                $"An active category named '{normalisedName}' already exists.");

        // ── 3. Apply domain update ────────────────────────────────────────────
        category.Update(
            name:        normalisedName,
            description: command.Description?.Trim(),
            updatedBy:   _currentUser.UserId!.Value,
            timestamp:   _dateTime.UtcNow);

        // ── 4. Persist ────────────────────────────────────────────────────────
        await _context.SaveChangesAsync(cancellationToken);

        return new UpdateCategoryResponse(category.Id, "Category updated successfully.");
    }
}
