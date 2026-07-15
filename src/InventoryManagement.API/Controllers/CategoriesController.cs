using Asp.Versioning;
using InventoryManagement.API.RateLimiting;
using InventoryManagement.API.Versioning;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Features.Category.Create;
using InventoryManagement.Application.Features.Category.Delete;
using InventoryManagement.Application.Features.Category.GetById;
using InventoryManagement.Application.Features.Category.GetCategories;
using InventoryManagement.Application.Features.Category.Search;
using InventoryManagement.Application.Features.Category.Update;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace InventoryManagement.API.Controllers;

/// <summary>
/// Manages the product category catalogue.
/// </summary>
[ApiController]
[ApiVersion(ApiVersions.V1)]
[Route("api/v{version:apiVersion}/[controller]")]
[Produces("application/json")]
[Consumes("application/json")]
[EnableRateLimiting(RateLimitPolicies.ReadOnly)]
public sealed class CategoriesController : ControllerBase
{
    private readonly ISender _sender;

    public CategoriesController(ISender sender)
    {
        _sender = sender;
    }

    // ── POST /api/v1/categories ───────────────────────────────────────────────

    /// <summary>Creates a new category.</summary>
    /// <param name="request">Category creation payload.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>201 Created</c> with a <c>Location</c> header and the new category id.
    /// </returns>
    /// <remarks>
    /// **Business rules enforced:**
    /// - Category name must be unique among active categories (case-insensitive).
    /// </remarks>
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    [ProducesResponseType(typeof(CreateCategoryResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CreateCategory(
        [FromBody] CreateCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateCategoryCommand(request.Name, request.Description);
        var result  = await _sender.Send(command, cancellationToken);

        return result.Match(
            onSuccess: response => CreatedAtAction(
                actionName: nameof(GetCategoryById),
                routeValues: new { id = response.Id },
                value: response),
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/categories ────────────────────────────────────────────────

    /// <summary>Returns a paginated list of active categories sorted by name.</summary>
    /// <param name="pageNumber">1-based page index (default: 1).</param>
    /// <param name="pageSize">Maximum items per page, 1–100 (default: 20).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>200 OK</c> with a <see cref="PagedResult{T}"/> of <see cref="GetCategoriesResponse"/>.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<GetCategoriesResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetCategories(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize   = 20,
        CancellationToken cancellationToken = default)
    {
        var query  = new GetCategoriesQuery(pageNumber, pageSize);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: paged => Ok(paged),
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/categories/search ─────────────────────────────────────────

    /// <summary>Searches active categories by keyword matched against Name and Description.</summary>
    /// <param name="keyword">Free-text search term (1–200 characters, case-insensitive).</param>
    /// <param name="pageNumber">1-based page index (default: 1).</param>
    /// <param name="pageSize">Maximum items per page, 1–100 (default: 20).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with a <see cref="PagedResult{T}"/> of <see cref="SearchCategoriesResponse"/>,
    /// or <c>422</c> when the keyword is empty or pagination parameters are out of range.
    /// </returns>
    [HttpGet("search")]
    [EnableRateLimiting(RateLimitPolicies.Search)]
    [ProducesResponseType(typeof(PagedResult<SearchCategoriesResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> SearchCategories(
        [FromQuery] string? keyword,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize   = 20,
        CancellationToken cancellationToken = default)
    {
        var query  = new SearchCategoriesQuery(keyword ?? string.Empty, pageNumber, pageSize);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: paged => Ok(paged),
            onFailure: MapErrorToResponse);
    }

    // ── GET /api/v1/categories/{id} ───────────────────────────────────────────

    /// <summary>Returns a single category by its unique identifier.</summary>
    /// <param name="id">The category's GUID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with full category detail, or <c>404 Not Found</c> when absent.
    /// </returns>
    [HttpGet("{id:guid}", Name = "GetCategoryById")]
    [ProducesResponseType(typeof(GetCategoryByIdResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetCategoryById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var query  = new GetCategoryByIdQuery(id);
        var result = await _sender.Send(query, cancellationToken);

        return result.Match(
            onSuccess: response => Ok(response),
            onFailure: MapErrorToResponse);
    }

    // ── PUT /api/v1/categories/{id} ───────────────────────────────────────────

    /// <summary>Replaces the editable fields of an existing category.</summary>
    /// <param name="id">The unique identifier of the category to update.</param>
    /// <param name="request">Full replacement payload.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with <see cref="UpdateCategoryResponse"/> on success.
    /// </returns>
    /// <remarks>
    /// **Business rules enforced:**
    /// - Category must exist.
    /// - New name must be unique among active categories (excluding the current one).
    /// </remarks>
    [HttpPut("{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    [ProducesResponseType(typeof(UpdateCategoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UpdateCategory(
        Guid id,
        [FromBody] UpdateCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateCategoryCommand(id, request.Name, request.Description);
        var result  = await _sender.Send(command, cancellationToken);

        return result.Match(
            onSuccess: response => Ok(response),
            onFailure: MapErrorToResponse);
    }

    // ── DELETE /api/v1/categories/{id} ────────────────────────────────────────

    /// <summary>Soft-deletes an existing category.</summary>
    /// <param name="id">The unique identifier of the category to delete.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>204 No Content</c> on success.
    /// <c>404 Not Found</c> when the category does not exist.
    /// <c>409 Conflict</c> when the category is already deleted or has active products.
    /// </returns>
    [HttpDelete("{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteCategory(
        Guid id,
        CancellationToken cancellationToken)
    {
        var command = new DeleteCategoryCommand(id);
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
