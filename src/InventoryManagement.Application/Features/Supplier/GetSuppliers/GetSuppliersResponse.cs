namespace InventoryManagement.Application.Features.Supplier.GetSuppliers;

/// <summary>
/// Lean supplier projection returned within a paginated list.
/// Uses <c>init</c>-property style so AutoMapper's <c>ProjectTo&lt;T&gt;()</c>
/// can generate a <c>MemberInitExpression</c> with a parameterless constructor.
/// Value objects are flattened to their string representations.
/// </summary>
public sealed record GetSuppliersResponse
{
    public Guid    Id            { get; init; }
    public string  Name          { get; init; } = default!;
    public string  Email         { get; init; } = default!;
    public string? Phone         { get; init; }
    public string? ContactPerson { get; init; }
}
