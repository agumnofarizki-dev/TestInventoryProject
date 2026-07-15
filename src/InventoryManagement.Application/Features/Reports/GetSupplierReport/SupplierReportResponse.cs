namespace InventoryManagement.Application.Features.Reports.GetSupplierReport;

/// <summary>
/// Supplier summary row returned by the Supplier Report.
///
/// <para>
/// <c>ActiveProductsCount</c> is the number of non-deleted products linked to
/// this supplier that have <c>Status = Active</c>.
/// </para>
///
/// <para>
/// <c>Status</c> reflects the visibility of the supplier within the system.
/// Because the global soft-delete query filter is applied automatically, only
/// non-deleted suppliers appear in this report; their status will always be
/// <c>"Active"</c>. A future extension may add an <c>IsActive</c> flag to the
/// Supplier domain entity for suspension without deletion.
/// </para>
/// </summary>
public sealed record SupplierReportResponse
{
    public required Guid    Id                  { get; init; }
    public required string  Name                { get; init; }
    public required string  Email               { get; init; }
    public          string? Phone               { get; init; }
    public          string? ContactPerson       { get; init; }
    public required int     ActiveProductsCount { get; init; }
    public required string  Status              { get; init; }
}
