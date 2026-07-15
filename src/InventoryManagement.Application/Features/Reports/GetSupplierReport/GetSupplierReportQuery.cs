using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Reports.GetSupplierReport;

/// <summary>
/// MediatR query returning a supplier report with active product counts.
/// Results are sorted alphabetically by supplier name.
/// </summary>
public sealed record GetSupplierReportQuery : IQuery<IReadOnlyList<SupplierReportResponse>>;
