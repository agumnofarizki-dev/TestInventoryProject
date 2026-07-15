namespace InventoryManagement.Application.Features.Category.Search;

/// <summary>
/// Category search result item.
/// Uses <c>init</c>-property style for <c>ProjectTo&lt;T&gt;()</c> compatibility.
/// </summary>
public sealed record SearchCategoriesResponse
{
    public Guid    Id          { get; init; }
    public string  Name        { get; init; } = default!;
    public string? Description { get; init; }
}
