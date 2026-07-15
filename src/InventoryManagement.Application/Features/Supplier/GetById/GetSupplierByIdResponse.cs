namespace InventoryManagement.Application.Features.Supplier.GetById;

/// <summary>
/// Full supplier detail returned by the Get Supplier By Id query.
/// Includes all scalar fields and the complete audit trail.
/// Value object properties are flattened to strings for API consumption.
/// </summary>
public sealed record GetSupplierByIdResponse
{
    public Guid      Id                { get; init; }
    public string    Name              { get; init; } = default!;
    public string    Email             { get; init; } = default!;
    public string?   Phone             { get; init; }
    public string?   AddressStreet     { get; init; }
    public string?   AddressCity       { get; init; }
    public string?   AddressState      { get; init; }
    public string?   AddressPostalCode { get; init; }
    public string?   AddressCountry    { get; init; }
    public string?   ContactPerson     { get; init; }
    public string?   Notes             { get; init; }
    public DateTime  CreatedAt         { get; init; }
    public Guid      CreatedBy         { get; init; }
    public DateTime  UpdatedAt         { get; init; }
    public Guid      UpdatedBy         { get; init; }
}
