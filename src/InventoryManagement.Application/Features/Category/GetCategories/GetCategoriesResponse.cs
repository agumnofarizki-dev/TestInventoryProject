namespace InventoryManagement.Application.Features.Category.GetCategories;

/// <summary>
/// Lean category projection returned within a paginated list.
/// Uses <c>init</c>-property style so AutoMapper's <c>ProjectTo&lt;T&gt;()</c>
/// can generate a <c>MemberInitExpression</c> with a parameterless constructor.
/// </summary>
public sealed record GetCategoriesResponse
{
    public Guid    Id          { get; init; }
    public string  Name        { get; init; } = default!;
    public string? Description { get; init; }
}
