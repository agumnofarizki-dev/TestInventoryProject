using Asp.Versioning;
using InventoryManagement.API.RateLimiting;
using InventoryManagement.API.Versioning;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Features.Supplier.Create;
using InventoryManagement.Application.Features.Supplier.Delete;
using InventoryManagement.Application.Features.Supplier.GetById;
using InventoryManagement.Application.Features.Supplier.GetSuppliers;
using InventoryManagement.Application.Features.Supplier.Search;
using InventoryManagement.Application.Features.Supplier.Update;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace InventoryManagement.API.Controllers;

/// <summary>
/// Manages the supplier catalogue.
/// </summary>
[ApiController]
[ApiVersion(ApiVersions.V1)]
[Route("api/v{version:apiVersion}/[controller]")]
[Produces("application/json")]
[Consumes("application/json")]
[EnableRateLimiting(RateLimitPolicies.ReadOnly)]
public sealed class SuppliersController : ControllerBase
{
    private readonly ISender _sender;

    public SuppliersController(ISender sender)
    {
        _sender = sender;
    }

    // ── POST /api/v1/suppliers ────────────────────────────────────────────────

    /// <summary>Creates a new supplier.</summary>
    /// <param name="request">Supplier creation payload.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>201 Created</c> with a <c>Location</c> header and the new supplier id.
    /// </returns>
    /// <remarks>
    /// **Business rules enforced:**
    /// - Supplier name must be unique among active suppliers (case-insensitive).
    /// - Supplier email must be unique among active suppliers.
    /// </remarks>
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    [ProducesResponseType(typeof(CreateSupplierResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CreateSupplier(
        [FromBody] CreateSupplierRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateSupplierCommand(
            request.Name,
            request.Email,
            request.Phone,
            request.AddressStreet,
            request.AddressCity,
            request.AddressState,
            request.AddressPostalCode,
            request.AddressCountry,
            request.ContactPerson,
            request.Notes);

        var result = await _sender.Send(command, cancellationToken);

        return result.Match(
            onSuccess: response => CreatedAtAction(
                actionName: nameof(GetSupplierById),
                routeValues: new { id = response.Id },
                value: response),
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/suppliers ─────────────────────────────────────────────────

    /// <summary>Returns a paginated list of active suppliers sorted by name.</summary>
    /// <param name="pageNumber">1-based page index (default: 1).</param>
    /// <param name="pageSize">Maximum items per page, 1–100 (default: 20).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>200 OK</c> with a <see cref="PagedResult{T}"/> of <see cref="GetSuppliersResponse"/>.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<GetSuppliersResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetSuppliers(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize   = 20,
        CancellationToken cancellationToken = default)
    {
        var query  = new GetSuppliersQuery(pageNumber, pageSize);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: paged => Ok(paged),
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/suppliers/search ──────────────────────────────────────────

    /// <summary>Searches active suppliers by keyword matched against Name, Email, ContactPerson and Phone.</summary>
    /// <param name="keyword">Free-text search term (1–200 characters, case-insensitive).</param>
    /// <param name="pageNumber">1-based page index (default: 1).</param>
    /// <param name="pageSize">Maximum items per page, 1–100 (default: 20).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with a <see cref="PagedResult{T}"/> of <see cref="SearchSuppliersResponse"/>,
    /// or <c>422</c> when the keyword is empty or pagination parameters are out of range.
    /// </returns>
    [HttpGet("search")]
    [EnableRateLimiting(RateLimitPolicies.Search)]
    [ProducesResponseType(typeof(PagedResult<SearchSuppliersResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> SearchSuppliers(
        [FromQuery] string? keyword,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize   = 20,
        CancellationToken cancellationToken = default)
    {
        var query  = new SearchSuppliersQuery(keyword ?? string.Empty, pageNumber, pageSize);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: paged => Ok(paged),
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/suppliers/{id} ────────────────────────────────────────────

    /// <summary>Returns a single supplier by its unique identifier.</summary>
    /// <param name="id">The supplier's GUID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with full supplier detail, or <c>404 Not Found</c> when absent.
    /// </returns>
    [HttpGet("{id:guid}", Name = "GetSupplierById")]
    [ProducesResponseType(typeof(GetSupplierByIdResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetSupplierById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var query  = new GetSupplierByIdQuery(id);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: response => Ok(response),
            onFailure: MapErrorToResponse);
    }

    // ── PUT /api/v1/suppliers/{id} ────────────────────────────────────────────

    /// <summary>Replaces the editable fields of an existing supplier.</summary>
    /// <param name="id">The unique identifier of the supplier to update.</param>
    /// <param name="request">Full replacement payload.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with <see cref="UpdateSupplierResponse"/> on success.
    /// </returns>
    /// <remarks>
    /// **Business rules enforced:**
    /// - Supplier must exist.
    /// - New name must be unique among active suppliers (excluding the current one).
    /// - New email must be unique among active suppliers (excluding the current one).
    /// </remarks>
    [HttpPut("{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    [ProducesResponseType(typeof(UpdateSupplierResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UpdateSupplier(
        Guid id,
        [FromBody] UpdateSupplierRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateSupplierCommand(
            id,
            request.Name,
            request.Email,
            request.Phone,
            request.AddressStreet,
            request.AddressCity,
            request.AddressState,
            request.AddressPostalCode,
            request.AddressCountry,
            request.ContactPerson,
            request.Notes);

        var result = await _sender.Send(command, cancellationToken);

        return result.Match(
            onSuccess: response => Ok(response),
            onFailure: MapErrorToResponse);
    }

    // ── DELETE /api/v1/suppliers/{id} ─────────────────────────────────────────

    /// <summary>Soft-deletes an existing supplier.</summary>
    /// <param name="id">The unique identifier of the supplier to delete.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>204 No Content</c> on success.
    /// <c>404 Not Found</c> when the supplier does not exist.
    /// <c>409 Conflict</c> when the supplier is already deleted or has active products.
    /// </returns>
    [HttpDelete("{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteSupplier(
        Guid id,
        CancellationToken cancellationToken)
    {
        var command = new DeleteSupplierCommand(id);
        var result  = await _sender.Send(command, cancellationToken);

        return result.Match(
            onSuccess: _ => NoContent(),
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
