namespace InventoryManagement.Application.Features.Supplier.Search;

/// <summary>
/// Supplier search result item.
/// Uses <c>init</c>-property style for <c>ProjectTo&lt;T&gt;()</c> compatibility.
/// Value objects are flattened to their string representations.
/// </summary>
public sealed record SearchSuppliersResponse
{
    public Guid    Id            { get; init; }
    public string  Name          { get; init; } = default!;
    public string  Email         { get; init; } = default!;
    public string? Phone         { get; init; }
    public string? ContactPerson { get; init; }
}
