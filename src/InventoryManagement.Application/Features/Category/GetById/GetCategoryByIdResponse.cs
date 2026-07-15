namespace InventoryManagement.Application.Features.Category.GetById;

/// <summary>
/// Full category detail returned by the Get Category By Id query.
/// Includes all scalar fields and the complete audit trail.
/// </summary>
public sealed record GetCategoryByIdResponse
{
    public Guid      Id          { get; init; }
    public string    Name        { get; init; } = default!;
    public string?   Description { get; init; }
    public DateTime  CreatedAt   { get; init; }
    public Guid      CreatedBy   { get; init; }
    public DateTime  UpdatedAt   { get; init; }
    public Guid      UpdatedBy   { get; init; }
}
