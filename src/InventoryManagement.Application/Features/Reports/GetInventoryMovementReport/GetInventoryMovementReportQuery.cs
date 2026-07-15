using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Reports.GetInventoryMovementReport;

/// <summary>
/// MediatR query that returns an aggregated inventory movement summary per product,
/// filtered by optional date range, product, supplier, and transaction type.
/// </summary>
public sealed record GetInventoryMovementReportQuery(
    Guid?     ProductId,
    Guid?     SupplierId,
    string?   TransactionType,
    DateTime? DateFrom,
    DateTime? DateTo
) : IQuery<IReadOnlyList<InventoryMovementReportResponse>>;
