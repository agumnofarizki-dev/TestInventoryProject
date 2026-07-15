using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Dashboard.GetTopMovingProducts;

/// <summary>
/// MediatR query returning the top-N products ranked by total inventory movement volume.
/// Supports an optional date range filter.
/// </summary>
/// <param name="TopN">Number of products to return. Validated to be between 1 and 50.</param>
/// <param name="DateFrom">Optional inclusive start of the date range filter.</param>
/// <param name="DateTo">Optional inclusive end of the date range filter.</param>
public sealed record GetTopMovingProductsQuery(
    int       TopN,
    DateTime? DateFrom,
    DateTime? DateTo
) : IQuery<IReadOnlyList<GetTopMovingProductsResponse>>;
