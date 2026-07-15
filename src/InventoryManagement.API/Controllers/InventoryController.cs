using Asp.Versioning;
using InventoryManagement.API.RateLimiting;
using InventoryManagement.API.Versioning;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Features.Inventory.GetCurrentStock;
using InventoryManagement.Application.Features.Inventory.GetStockHistory;
using InventoryManagement.Application.Features.Inventory.StockAdjustment;
using InventoryManagement.Application.Features.Inventory.StockIn;
using InventoryManagement.Application.Features.Inventory.StockOut;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace InventoryManagement.API.Controllers;

/// <summary>
/// Manages inventory movements (stock-in, stock-out, adjustments) and provides
/// current stock levels and transaction history.
/// </summary>
[ApiController]
[ApiVersion(ApiVersions.V1)]
[Route("api/v{version:apiVersion}/inventory")]
[Produces("application/json")]
[Consumes("application/json")]
[EnableRateLimiting(RateLimitPolicies.Write)]
public sealed class InventoryController : ControllerBase
{
    private readonly ISender _sender;

    public InventoryController(ISender sender)
    {
        _sender = sender;
    }

    // ── POST /api/v1/inventory/stock-in ──────────────────────────────────────

    /// <summary>Records a stock-in movement, increasing a product's CurrentStock.</summary>
    /// <param name="request">Stock-in payload.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>200 OK</c> with the created transaction details.</returns>
    [HttpPost("stock-in")]
    [ProducesResponseType(typeof(StockInResponse),   StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails),    StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails),    StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails),    StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails),    StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> StockIn(
        [FromBody] StockInRequest request,
        CancellationToken         cancellationToken)
    {
        var command = new StockInCommand(
            request.ProductId,
            request.Quantity,
            request.SupplierId,
            request.ReferenceNumber,
            request.Notes);

        var result = await _sender.Send(command, cancellationToken);

        return result.Match(
            onSuccess: Ok,
            onFailure: MapErrorToResponse);
    }

    // ── POST /api/v1/inventory/stock-out ─────────────────────────────────────

    /// <summary>Records a stock-out movement, decreasing a product's CurrentStock.</summary>
    /// <param name="request">Stock-out payload.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with the created transaction details, or
    /// <c>422</c> when there is insufficient stock.
    /// </returns>
    [HttpPost("stock-out")]
    [ProducesResponseType(typeof(StockOutResponse),  StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails),    StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails),    StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails),    StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails),    StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> StockOut(
        [FromBody] StockOutRequest request,
        CancellationToken          cancellationToken)
    {
        var command = new StockOutCommand(
            request.ProductId,
            request.Quantity,
            request.ReferenceNumber,
            request.Notes);

        var result = await _sender.Send(command, cancellationToken);

        return result.Match(
            onSuccess: Ok,
            onFailure: MapErrorToResponse);
    }

    // ── POST /api/v1/inventory/adjustment ────────────────────────────────────

    /// <summary>Adjusts a product's stock level up or down with a mandatory reason.</summary>
    /// <param name="request">Adjustment payload.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with the created transaction details, or
    /// <c>422</c> when there is insufficient stock (decrease adjustments only).
    /// </returns>
    [HttpPost("adjustment")]
    [ProducesResponseType(typeof(StockAdjustmentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails),          StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails),          StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails),          StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails),          StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> StockAdjustment(
        [FromBody] StockAdjustmentRequest request,
        CancellationToken                 cancellationToken)
    {
        var command = new StockAdjustmentCommand(
            request.ProductId,
            request.Quantity,
            request.IsIncrease,
            request.Reason);

        var result = await _sender.Send(command, cancellationToken);

        return result.Match(
            onSuccess: Ok,
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/inventory/current-stock ──────────────────────────────────

    /// <summary>Returns a paginated list of all non-deleted products with their current stock levels.</summary>
    /// <param name="pageNumber">1-based page index (default: 1).</param>
    /// <param name="pageSize">Maximum items per page, 1–100 (default: 20).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>200 OK</c> with a <see cref="PagedResult{T}"/> of <see cref="GetCurrentStockResponse"/>.</returns>
    [HttpGet("current-stock")]
    [EnableRateLimiting(RateLimitPolicies.ReadOnly)]
    [ProducesResponseType(typeof(PagedResult<GetCurrentStockResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails),                       StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails),                       StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetCurrentStock(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize   = 20,
        CancellationToken cancellationToken = default)
    {
        var query  = new GetCurrentStockQuery(pageNumber, pageSize);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: Ok,
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/inventory/history ────────────────────────────────────────

    /// <summary>Returns a paginated, date-descending list of inventory transactions.</summary>
    /// <param name="productId">Optional filter by product ID.</param>
    /// <param name="transactionType">Optional filter: <c>StockIn</c> or <c>StockOut</c>.</param>
    /// <param name="dateFrom">Optional start of the date range (inclusive).</param>
    /// <param name="dateTo">Optional end of the date range (inclusive).</param>
    /// <param name="pageNumber">1-based page index (default: 1).</param>
    /// <param name="pageSize">Maximum items per page, 1–100 (default: 20).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>200 OK</c> with a <see cref="PagedResult{T}"/> of <see cref="GetStockHistoryResponse"/>.</returns>
    [HttpGet("history")]
    [EnableRateLimiting(RateLimitPolicies.ReadOnly)]
    [ProducesResponseType(typeof(PagedResult<GetStockHistoryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails),                       StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails),                       StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetStockHistory(
        [FromQuery] Guid?     productId       = null,
        [FromQuery] string?   transactionType = null,
        [FromQuery] DateTime? dateFrom        = null,
        [FromQuery] DateTime? dateTo          = null,
        [FromQuery] int       pageNumber      = 1,
        [FromQuery] int       pageSize        = 20,
        CancellationToken     cancellationToken = default)
    {
        var query  = new GetStockHistoryQuery(productId, transactionType, dateFrom, dateTo, pageNumber, pageSize);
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
