using Asp.Versioning;
using InventoryManagement.API.RateLimiting;
using InventoryManagement.API.Versioning;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Features.Product.Create;
using InventoryManagement.Application.Features.Product.GetById;
using InventoryManagement.Application.Features.Product.GetProducts;
using InventoryManagement.Application.Features.Product.Search;
using InventoryManagement.Application.Features.Product.Delete;
using InventoryManagement.Application.Features.Product.Update;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace InventoryManagement.API.Controllers;

/// <summary>
/// Manages the product catalogue.
/// </summary>
[ApiController]
[ApiVersion(ApiVersions.V1)]
[Route("api/v{version:apiVersion}/[controller]")]
[Produces("application/json")]
[Consumes("application/json")]
[EnableRateLimiting(RateLimitPolicies.ReadOnly)]
public sealed class ProductsController : ControllerBase
{
    private readonly ISender _sender;

    public ProductsController(ISender sender)
    {
        _sender = sender;
    }

    // ── POST /api/v1/products ─────────────────────────────────────────────────

    /// <summary>Creates a new product.</summary>
    /// <param name="request">Product creation payload.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>201 Created</c> with a <c>Location</c> header pointing to the new resource
    /// and a body containing the product's generated identifier.
    /// </returns>
    /// <remarks>
    /// **Business rules enforced:**
    /// - Category must exist.
    /// - Supplier must exist when provided.
    /// - SKU must be unique (case-insensitive).
    /// - Barcode must be unique when provided.
    /// </remarks>
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    [ProducesResponseType(typeof(CreateProductResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CreateProduct(
        [FromBody] CreateProductRequest request,
        CancellationToken cancellationToken)
    {
        // Map API request → MediatR command.
        // Property names are identical; no AutoMapper profile needed for this
        // thin, 1-to-1 translation — a manual record constructor is clearer.
        var command = new CreateProductCommand(
            request.Name,
            request.Description,
            request.Sku,
            request.Barcode,
            request.Price,
            request.CostPrice,
            request.InitialStock,
            request.LowStockThreshold,
            request.CategoryId,
            request.SupplierId);

        var result = await _sender.Send(command, cancellationToken);

        return result.Match(
            onSuccess: response => CreatedAtAction(
                actionName: nameof(GetProductById),
                routeValues: new { id = response.Id },
                value: response),
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/products ──────────────────────────────────────────────────

    /// <summary>Returns a paginated list of products sorted by name ascending.</summary>
    /// <param name="pageNumber">1-based page index (default: 1).</param>
    /// <param name="pageSize">Maximum items per page (default: 20).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with a <see cref="PagedResult{T}"/> of <see cref="GetProductsResponse"/>,
    /// including pagination metadata (<c>totalCount</c>, <c>totalPages</c>,
    /// <c>hasNextPage</c>, <c>hasPreviousPage</c>).
    /// </returns>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<GetProductsResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetProducts(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize   = 20,
        CancellationToken cancellationToken = default)
    {
        var query  = new GetProductsQuery(pageNumber, pageSize);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: pagedResult => Ok(pagedResult),
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/products/search ──────────────────────────────────────────

    /// <summary>Searches products by keyword matched against Name, SKU, and Barcode.</summary>
    /// <param name="keyword">Free-text search term (1–200 characters, case-insensitive).</param>
    /// <param name="pageNumber">1-based page index (default: 1).</param>
    /// <param name="pageSize">Maximum items per page, 1–100 (default: 20).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with a <see cref="PagedResult{T}"/> of <see cref="SearchProductsResponse"/>,
    /// or <c>422 Unprocessable Entity</c> when the keyword is empty or pagination
    /// parameters are out of range.
    /// </returns>
    [HttpGet("search")]
    [EnableRateLimiting(RateLimitPolicies.Search)]
    [ProducesResponseType(typeof(PagedResult<SearchProductsResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> SearchProducts(
        [FromQuery] string? keyword,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize   = 20,
        CancellationToken cancellationToken = default)
    {
        // Pass the raw keyword (possibly null) to the query.  The validator
        // rejects null, empty, and whitespace-only values before the handler runs.
        var query  = new SearchProductsQuery(keyword ?? string.Empty, pageNumber, pageSize);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: pagedResult => Ok(pagedResult),
            onFailure: MapErrorToResponse);
    }

    // ── PUT /api/v1/products/{id} ─────────────────────────────────────────────

    /// <summary>Replaces all editable fields of an existing product.</summary>
    /// <param name="id">The unique identifier of the product to update.</param>
    /// <param name="request">Full replacement payload for all editable fields.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with <see cref="UpdateProductResponse"/> containing the
    /// product id and a confirmation message.
    /// </returns>
    /// <remarks>
    /// **Editable fields:** Name, Description, Barcode, SellingPrice, PurchasePrice,
    /// MinimumStock, CategoryId, SupplierId, Status.
    ///
    /// **Immutable fields:** SKU (submit the original value — any mismatch returns
    /// <c>409 Conflict</c>), CurrentStock (managed exclusively by StockIn/StockOut).
    ///
    /// **Business rules enforced:**
    /// - Product must exist.
    /// - Submitted SKU must match the stored SKU (immutability guard).
    /// - Barcode must be globally unique when changed.
    /// - Category must exist.
    /// - Supplier must exist when provided.
    /// </remarks>
    [HttpPut("{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    [ProducesResponseType(typeof(UpdateProductResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UpdateProduct(
        Guid id,
        [FromBody] UpdateProductRequest request,
        CancellationToken cancellationToken)
    {
        // The route {id} is the authoritative product identifier.
        // UpdateProductRequest intentionally has no Id field — the client must
        // not be able to redirect an update to a different resource by embedding
        // a different id in the body.  The two sources of identity are therefore
        // always in agreement by construction.
        var command = new UpdateProductCommand(
            id,
            request.Name,
            request.Description,
            request.Sku,
            request.Barcode,
            request.SellingPrice,
            request.PurchasePrice,
            request.MinimumStock,
            request.CategoryId,
            request.SupplierId,
            request.Status);

        var result = await _sender.Send(command, cancellationToken);

        return result.Match(
            onSuccess: response => Ok(response),
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/products/{id} ─────────────────────────────────────────────

    /// <summary>Returns a single product by its unique identifier.</summary>
    /// <param name="id">The product's GUID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with the full product detail, or <c>404 Not Found</c>
    /// when no product with the supplied <paramref name="id"/> exists.
    /// </returns>
    [HttpGet("{id:guid}", Name = "GetProductById")]
    [ProducesResponseType(typeof(GetProductByIdResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetProductById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var query  = new GetProductByIdQuery(id);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: response => Ok(response),
            onFailure: MapErrorToResponse);
    }

    // ── DELETE /api/v1/products/{id} ──────────────────────────────────────────

    /// <summary>Soft-deletes an existing product by its unique identifier.</summary>
    /// <param name="id">The unique identifier of the product to delete.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>204 No Content</c> on success.
    /// <c>404 Not Found</c> when no product with the supplied <paramref name="id"/> exists.
    /// <c>409 Conflict</c> when the product has already been soft-deleted.
    /// </returns>
    /// <remarks>
    /// **Soft delete only** — the record is never physically removed.
    /// The product row is retained in the database with <c>isDeleted = true</c>,
    /// preserving all inventory transactions, audit history, and supplier references.
    ///
    /// Re-submitting this request for the same id after a successful deletion
    /// returns <c>409 Conflict</c> rather than <c>204</c> because the handler
    /// distinguishes "never existed" from "already deleted", allowing clients
    /// to detect duplicate or stale requests.
    /// </remarks>
    [HttpDelete("{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteProduct(
        Guid id,
        CancellationToken cancellationToken)
    {
        var command = new DeleteProductCommand(id);
        var result  = await _sender.Send(command, cancellationToken);

        return result.Match(
            onSuccess: _ => NoContent(),
            onFailure: MapErrorToResponse);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Maps a domain <see cref="Error"/> to the appropriate RFC 7807 HTTP response.
    /// <para>
    /// Centralised here so the switch is written once regardless of how many
    /// action methods this controller eventually exposes.
    /// </para>
    /// </summary>
    private IActionResult MapErrorToResponse(Error error) =>
        error.Type switch
        {
            ErrorType.NotFound     => NotFound(ToProblem(error, StatusCodes.Status404NotFound)),
            ErrorType.Conflict     => Conflict(ToProblem(error, StatusCodes.Status409Conflict)),
            ErrorType.Validation   => UnprocessableEntity(ToProblem(error, StatusCodes.Status422UnprocessableEntity)),
            ErrorType.Forbidden    => Forbid(),
            ErrorType.Unauthorized => Unauthorized(),
            _                     => BadRequest(ToProblem(error, StatusCodes.Status400BadRequest))
        };

    /// <summary>
    /// Builds an RFC 7807 <see cref="ProblemDetails"/> from a domain <see cref="Error"/>.
    /// </summary>
    private static ProblemDetails ToProblem(Error error, int status) =>
        new()
        {
            Title  = error.Code,
            Detail = error.Description,
            Status = status,
            Type   = $"https://httpstatuses.io/{status}"
        };
}
