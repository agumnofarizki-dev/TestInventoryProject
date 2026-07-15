using InventoryManagement.Application.Common;
using InventoryManagement.Application.Common.Observability;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Category.Create;

/// <summary>
/// Handles <see cref="CreateCategoryCommand"/>.
///
/// <para>
/// <strong>Steps:</strong>
/// <list type="number">
///   <item>Verify the name is unique among active categories (case-insensitive).</item>
///   <item>Construct the <see cref="Domain.Entities.Category"/> aggregate.</item>
///   <item>Persist and return <see cref="CreateCategoryResponse"/> with the new id.</item>
/// </list>
/// </para>
/// </summary>
public sealed class CreateCategoryHandler
    : ICommandHandler<CreateCategoryCommand, CreateCategoryResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUser          _currentUser;
    private readonly IDateTime             _dateTime;

    public CreateCategoryHandler(
        IApplicationDbContext context,
        ICurrentUser          currentUser,
        IDateTime             dateTime)
    {
        _context     = context;
        _currentUser = currentUser;
        _dateTime    = dateTime;
    }

    public async Task<Result<CreateCategoryResponse>> Handle(
        CreateCategoryCommand command,
        CancellationToken     cancellationToken)
    {
        // ── 1. Name must be unique among active categories ────────────────────
        var normalisedName = command.Name.Trim();

        var nameTaken = await _context.Categories
            .AnyAsync(
                c => c.Name.ToLower() == normalisedName.ToLower(),
                cancellationToken);

        if (nameTaken)
            return Error.Conflict(
                "Category.DuplicateName",
                $"An active category named '{normalisedName}' already exists.");

        // ── 2. Construct aggregate ────────────────────────────────────────────
        var category = new Domain.Entities.Category(
            name:        normalisedName,
            description: command.Description?.Trim(),
            createdBy:   _currentUser.UserId!.Value,
            timestamp:   _dateTime.UtcNow);

        // ── 3. Persist ────────────────────────────────────────────────────────
        _context.Categories.Add(category);
        await _context.SaveChangesAsync(cancellationToken);

        AppMetrics.CategoriesCreated.Add(1);
        return new CreateCategoryResponse(category.Id);
    }
}
