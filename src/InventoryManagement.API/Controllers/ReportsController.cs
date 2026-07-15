using Asp.Versioning;
using InventoryManagement.API.RateLimiting;
using InventoryManagement.API.Versioning;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Features.Reports.GetInventoryMovementReport;
using InventoryManagement.Application.Features.Reports.GetLowStockReport;
using InventoryManagement.Application.Features.Reports.GetProductReport;
using InventoryManagement.Application.Features.Reports.GetStockBalanceReport;
using InventoryManagement.Application.Features.Reports.GetSupplierReport;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace InventoryManagement.API.Controllers;

/// <summary>
/// Provides read-only reporting endpoints for inventory analysis and export.
/// All endpoints are query-only — no state is mutated.
/// </summary>
[ApiController]
[ApiVersion(ApiVersions.V1)]
[Route("api/v{version:apiVersion}/reports")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitPolicies.ReadOnly)]
public sealed class ReportsController : ControllerBase
{
    private readonly ISender _sender;

    public ReportsController(ISender sender)
    {
        _sender = sender;
    }

    // ── GET /api/v1/reports/inventory-movement ────────────────────────────────

    /// <summary>
    /// Returns a per-product inventory movement report aggregating StockIn and StockOut
    /// quantities, opening stock, and closing stock over an optional date range.
    /// </summary>
    /// <param name="productId">Optional. Filter results to a specific product.</param>
    /// <param name="supplierId">Optional. Filter results to transactions linked to a specific supplier.</param>
    /// <param name="transactionType">
    /// Optional. Filter by transaction direction.
    /// Accepted values (case-insensitive): <c>StockIn</c>, <c>StockOut</c>.
    /// </param>
    /// <param name="dateFrom">Optional inclusive start of the date range.</param>
    /// <param name="dateTo">Optional inclusive end of the date range.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with a list of <see cref="InventoryMovementReportResponse"/> sorted by product name.
    /// Returns an empty array when no transactions match the supplied filters.
    /// </returns>
    [HttpGet("inventory-movement")]
    [ProducesResponseType(typeof(IReadOnlyList<InventoryMovementReportResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetInventoryMovementReport(
        [FromQuery] Guid?     productId       = null,
        [FromQuery] Guid?     supplierId      = null,
        [FromQuery] string?   transactionType = null,
        [FromQuery] DateTime? dateFrom        = null,
        [FromQuery] DateTime? dateTo          = null,
        CancellationToken     cancellationToken = default)
    {
        var query  = new GetInventoryMovementReportQuery(productId, supplierId, transactionType, dateFrom, dateTo);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: Ok,
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/reports/stock-balance ─────────────────────────────────────

    /// <summary>
    /// Returns a paginated stock balance snapshot for every active product, including
    /// category name, supplier name, current stock, minimum stock, and a computed stock status.
    /// </summary>
    /// <param name="pageNumber">1-based page index (default: 1).</param>
    /// <param name="pageSize">Maximum items per page, 1–100 (default: 20).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with a <see cref="PagedResult{T}"/> of <see cref="StockBalanceReportResponse"/>,
    /// sorted alphabetically by product name.
    /// </returns>
    [HttpGet("stock-balance")]
    [ProducesResponseType(typeof(PagedResult<StockBalanceReportResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetStockBalanceReport(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize   = 20,
        CancellationToken cancellationToken = default)
    {
        var query  = new GetStockBalanceReportQuery(pageNumber, pageSize);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: Ok,
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/reports/low-stock ─────────────────────────────────────────

    /// <summary>
    /// Returns a paginated list of products whose current stock is at or below the
    /// low-stock threshold, optionally filtered by category and/or supplier.
    /// Results are sorted by <c>CurrentStock ASC</c> (most critical first).
    /// </summary>
    /// <param name="categoryId">Optional. Filter results to products in the specified category.</param>
    /// <param name="supplierId">Optional. Filter results to products from the specified supplier.</param>
    /// <param name="pageNumber">1-based page index (default: 1).</param>
    /// <param name="pageSize">Maximum items per page, 1–100 (default: 20).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with a <see cref="PagedResult{T}"/> of <see cref="LowStockReportResponse"/>.
    /// </returns>
    [HttpGet("low-stock")]
    [ProducesResponseType(typeof(PagedResult<LowStockReportResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetLowStockReport(
        [FromQuery] Guid? categoryId = null,
        [FromQuery] Guid? supplierId = null,
        [FromQuery] int   pageNumber = 1,
        [FromQuery] int   pageSize   = 20,
        CancellationToken cancellationToken = default)
    {
        var query  = new GetLowStockReportQuery(categoryId, supplierId, pageNumber, pageSize);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: Ok,
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/reports/products ──────────────────────────────────────────

    /// <summary>
    /// Returns a paginated product report with full product details including
    /// category name, supplier name, pricing, and stock levels.
    /// Supports free-text search over product name and SKU.
    /// </summary>
    /// <param name="search">
    /// Optional. Case-insensitive substring match against product name and SKU.
    /// Maximum 200 characters.
    /// </param>
    /// <param name="categoryId">Optional. Restrict results to the specified category.</param>
    /// <param name="supplierId">Optional. Restrict results to the specified supplier.</param>
    /// <param name="status">
    /// Optional. Filter by product lifecycle status.
    /// Accepted values (case-insensitive): <c>Active</c>, <c>Inactive</c>, <c>Discontinued</c>.
    /// </param>
    /// <param name="pageNumber">1-based page index (default: 1).</param>
    /// <param name="pageSize">Maximum items per page, 1–100 (default: 20).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with a <see cref="PagedResult{T}"/> of <see cref="ProductReportResponse"/>,
    /// sorted alphabetically by product name.
    /// </returns>
    [HttpGet("products")]
    [ProducesResponseType(typeof(PagedResult<ProductReportResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetProductReport(
        [FromQuery] string? search     = null,
        [FromQuery] Guid?   categoryId = null,
        [FromQuery] Guid?   supplierId = null,
        [FromQuery] string? status     = null,
        [FromQuery] int     pageNumber = 1,
        [FromQuery] int     pageSize   = 20,
        CancellationToken   cancellationToken = default)
    {
        var query  = new GetProductReportQuery(search, categoryId, supplierId, status, pageNumber, pageSize);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: Ok,
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/reports/suppliers ─────────────────────────────────────────

    /// <summary>
    /// Returns a list of all active suppliers with their active product count and status.
    /// Soft-deleted suppliers are excluded automatically by the global query filter.
    /// Results are sorted alphabetically by supplier name.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with a list of <see cref="SupplierReportResponse"/> sorted by supplier name.
    /// </returns>
    [HttpGet("suppliers")]
    [ProducesResponseType(typeof(IReadOnlyList<SupplierReportResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetSupplierReport(CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new GetSupplierReportQuery(), cancellationToken);

        return result.Match(
            onSuccess: Ok,
            onFailure: MapErrorToResponse);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private IActionResult MapErrorToResponse(Error error) =>
        error.Type switch
        {
            ErrorType.NotFound     => NotFound(ToProblem(error, StatusCodes.Status404NotFound)),
            ErrorType.Conflict     => Conflict(ToProblem(error, StatusCodes.Status409Conflict)),
            ErrorType.Validation   => UnprocessableEntity(ToProblem(error, StatusCodes.Status422UnprocessableEntity)),
            ErrorType.Forbidden    => Forbid(),
            ErrorType.Unauthorized => Unauthorized(),
            _                      => BadRequest(ToProblem(error, StatusCodes.Status400BadRequest))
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
