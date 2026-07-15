using Asp.Versioning;
using InventoryManagement.API.RateLimiting;
using InventoryManagement.API.Versioning;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Features.Dashboard.GetInventoryMovement;
using InventoryManagement.Application.Features.Dashboard.GetLowStockProducts;
using InventoryManagement.Application.Features.Dashboard.GetRecentTransactions;
using InventoryManagement.Application.Features.Dashboard.GetSummary;
using InventoryManagement.Application.Features.Dashboard.GetTopMovingProducts;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace InventoryManagement.API.Controllers;

/// <summary>
/// Provides read-only aggregated data for the inventory management dashboard.
/// All endpoints are query-only — no state is mutated.
/// </summary>
[ApiController]
[ApiVersion(ApiVersions.V1)]
[Route("api/v{version:apiVersion}/dashboard")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitPolicies.ReadOnly)]
public sealed class DashboardController : ControllerBase
{
    private readonly ISender _sender;

    public DashboardController(ISender sender)
    {
        _sender = sender;
    }

    // ── GET /api/v1/dashboard/summary ─────────────────────────────────────────

    /// <summary>Returns aggregate counts and totals for the main dashboard summary widget.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with <see cref="GetSummaryResponse"/> containing:
    /// total products, categories, suppliers, current inventory quantity and low-stock count.
    /// </returns>
    /// <remarks>
    /// This endpoint performs five lightweight SQL aggregate queries.
    /// It is a strong candidate for Redis caching with a TTL of 30–60 seconds.
    /// </remarks>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(GetSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails),     StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetSummary(CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new GetSummaryQuery(), cancellationToken);

        return result.Match(
            onSuccess: Ok,
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/dashboard/low-stock ───────────────────────────────────────

    /// <summary>Returns a paginated list of products whose current stock is at or below the low-stock threshold.</summary>
    /// <param name="pageNumber">1-based page index (default: 1).</param>
    /// <param name="pageSize">Maximum items per page, 1–100 (default: 20).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with a <see cref="PagedResult{T}"/> of <see cref="GetLowStockProductsResponse"/>,
    /// sorted by <c>CurrentStock ASC</c> (most critical first).
    /// </returns>
    [HttpGet("low-stock")]
    [ProducesResponseType(typeof(PagedResult<GetLowStockProductsResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails),                           StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails),                           StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetLowStockProducts(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize   = 20,
        CancellationToken cancellationToken = default)
    {
        var query  = new GetLowStockProductsQuery(pageNumber, pageSize);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: Ok,
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/dashboard/recent-transactions ─────────────────────────────

    /// <summary>Returns a paginated list of the most recent inventory transactions.</summary>
    /// <param name="pageNumber">1-based page index (default: 1).</param>
    /// <param name="pageSize">Maximum items per page, 1–100 (default: 10).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with a <see cref="PagedResult{T}"/> of <see cref="GetRecentTransactionsResponse"/>,
    /// sorted by <c>TransactionDate DESC</c>.
    /// Each item includes the operator's full name resolved via a LEFT JOIN to the users table.
    /// </returns>
    [HttpGet("recent-transactions")]
    [ProducesResponseType(typeof(PagedResult<GetRecentTransactionsResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails),                             StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails),                             StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetRecentTransactions(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize   = 10,
        CancellationToken cancellationToken = default)
    {
        var query  = new GetRecentTransactionsQuery(pageNumber, pageSize);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: Ok,
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/dashboard/inventory-movement ──────────────────────────────

    /// <summary>Returns aggregated StockIn / StockOut statistics grouped by the specified time period.</summary>
    /// <param name="period">
    /// Grouping granularity. One of: <c>Daily</c>, <c>Weekly</c>, <c>Monthly</c>.
    /// Case-insensitive. Defaults to <c>Monthly</c>.
    /// </param>
    /// <param name="dateFrom">Optional inclusive start of the date range.</param>
    /// <param name="dateTo">Optional inclusive end of the date range.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with <see cref="GetInventoryMovementResponse"/> containing ordered data points
    /// suitable for rendering a bar or line chart.
    /// </returns>
    [HttpGet("inventory-movement")]
    [ProducesResponseType(typeof(GetInventoryMovementResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails),               StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails),               StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetInventoryMovement(
        [FromQuery] string?   period   = null,
        [FromQuery] DateTime? dateFrom = null,
        [FromQuery] DateTime? dateTo   = null,
        CancellationToken     cancellationToken = default)
    {
        var resolvedPeriod = period ?? "Monthly";
        var query  = new GetInventoryMovementQuery(resolvedPeriod, dateFrom, dateTo);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: Ok,
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/dashboard/top-moving-products ─────────────────────────────

    /// <summary>Returns the top-N products ranked by total inventory movement volume.</summary>
    /// <param name="topN">Number of products to return. Must be between 1 and 50. Defaults to 10.</param>
    /// <param name="dateFrom">Optional inclusive start of the date range filter.</param>
    /// <param name="dateTo">Optional inclusive end of the date range filter.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with an ordered list of <see cref="GetTopMovingProductsResponse"/>,
    /// sorted by <c>TotalMovement DESC</c>.
    /// </returns>
    [HttpGet("top-moving-products")]
    [ProducesResponseType(typeof(IReadOnlyList<GetTopMovingProductsResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails),                              StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails),                              StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetTopMovingProducts(
        [FromQuery] int       topN     = 10,
        [FromQuery] DateTime? dateFrom = null,
        [FromQuery] DateTime? dateTo   = null,
        CancellationToken     cancellationToken = default)
    {
        var query  = new GetTopMovingProductsQuery(topN, dateFrom, dateTo);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: Ok,
            onFailure: MapErrorToResponse);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private IActionResult MapErrorToResponse(Error error) =>
        error.Type switch
        {
            ErrorType.NotFound   => NotFound(ToProblem(error, StatusCodes.Status404NotFound)),
            ErrorType.Conflict   => Conflict(ToProblem(error, StatusCodes.Status409Conflict)),
            ErrorType.Validation => UnprocessableEntity(ToProblem(error, StatusCodes.Status422UnprocessableEntity)),
            ErrorType.Forbidden  => Forbid(),
            ErrorType.Unauthorized => Unauthorized(),
            _                    => BadRequest(ToProblem(error, StatusCodes.Status400BadRequest))
        };

    private static ProblemDetails ToProblem(Error error, int status) =>
        new()
        {
            Title  = error.Code,
            Detail = error.Description,
            Status = status,
            Type   = $"https://httpstatuses.io/{status}"
        };
}
