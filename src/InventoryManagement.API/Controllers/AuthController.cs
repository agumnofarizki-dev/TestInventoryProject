using Asp.Versioning;
using InventoryManagement.API.RateLimiting;
using InventoryManagement.API.Versioning;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Features.Authentication.GetCurrentUser;
using InventoryManagement.Application.Features.Authentication.Login;
using InventoryManagement.Application.Features.Authentication.Logout;
using InventoryManagement.Application.Features.Authentication.RefreshToken;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace InventoryManagement.API.Controllers;

/// <summary>
/// Handles user authentication: login, token refresh, and logout.
/// </summary>
[ApiController]
[ApiVersion(ApiVersions.V1)]
[Route("api/v{version:apiVersion}/auth")]
[Produces("application/json")]
[Consumes("application/json")]
[EnableRateLimiting(RateLimitPolicies.Authentication)]
public sealed class AuthController : ControllerBase
{
    private readonly ISender _sender;

    public AuthController(ISender sender)
    {
        _sender = sender;
    }

    // ── GET /api/v1/auth/me ───────────────────────────────────────────────────

    /// <summary>Returns the profile of the currently authenticated user.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with <see cref="GetCurrentUserResponse"/> on success.
    /// <c>401 Unauthorized</c> when the request lacks a valid JWT.
    /// </returns>
    [HttpGet("me")]
    [EnableRateLimiting(RateLimitPolicies.ReadOnly)]
    [ProducesResponseType(typeof(GetCurrentUserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetCurrentUser(CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new GetCurrentUserQuery(), cancellationToken);

        return result.Match(
            onSuccess: response => Ok(response),
            onFailure: MapErrorToResponse);
    }

    // ── POST /api/v1/auth/login ───────────────────────────────────────────────

    /// <summary>Authenticates a user and issues a JWT access token and refresh token.</summary>
    /// <param name="request">Credentials payload.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with <see cref="LoginResponse"/> on success.
    /// <c>401 Unauthorized</c> when credentials are invalid, account is inactive, or account is locked.
    /// <c>422 Unprocessable Entity</c> when the request body fails validation.
    /// </returns>
    /// <remarks>
    /// **Security notes:**
    /// - The response deliberately does not distinguish between "user not found" and
    ///   "wrong password" to prevent username-enumeration attacks.
    /// - Rate-limited to 10 requests per 15 minutes per client IP.
    /// </remarks>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken       cancellationToken)
    {
        var command = new LoginCommand(
            UsernameOrEmail: request.UsernameOrEmail,
            Password:        request.Password,
            DeviceName:      request.DeviceName,
            IpAddress:       HttpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent:       Request.Headers.UserAgent.ToString());

        var result = await _sender.Send(command, cancellationToken);

        return result.Match(
            onSuccess: response => Ok(response),
            onFailure: MapErrorToResponse);
    }

    // ── POST /api/v1/auth/refresh-token ───────────────────────────────────────

    /// <summary>Rotates a refresh token and issues a new JWT access token.</summary>
    /// <param name="request">Refresh token payload.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>200 OK</c> with <see cref="RefreshTokenResponse"/> on success.
    /// <c>401 Unauthorized</c> when the token is invalid, expired, or revoked.
    /// <c>422 Unprocessable Entity</c> when the request body fails validation.
    /// </returns>
    /// <remarks>
    /// **Token rotation:** Each call invalidates the presented refresh token and
    /// issues a fresh one. Presenting a previously-rotated token is detected as a
    /// replay attack and terminates all sessions for the account.
    /// </remarks>
    [HttpPost("refresh-token")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(RefreshTokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> RefreshToken(
        [FromBody] RefreshTokenRequest request,
        CancellationToken              cancellationToken)
    {
        var command = new RefreshTokenCommand(
            RefreshToken: request.RefreshToken,
            IpAddress:    HttpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent:    Request.Headers.UserAgent.ToString());

        var result = await _sender.Send(command, cancellationToken);

        return result.Match(
            onSuccess: response => Ok(response),
            onFailure: MapErrorToResponse);
    }

    // ── POST /api/v1/auth/logout ──────────────────────────────────────────────

    /// <summary>Revokes a refresh token, ending the associated session.</summary>
    /// <param name="request">The refresh token to revoke.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// <c>204 No Content</c> always — even when the token is unknown or already
    /// revoked, to prevent token-existence enumeration.
    /// <c>422 Unprocessable Entity</c> when the request body fails validation.
    /// </returns>
    /// <remarks>
    /// **Access tokens are not invalidated.** JWTs remain usable until their
    /// <c>exp</c> claim elapses. Keep the access-token lifetime short (default 60 min).
    /// </remarks>
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Logout(
        [FromBody] LogoutRequest request,
        CancellationToken        cancellationToken)
    {
        var command = new LogoutCommand(
            RefreshToken: request.RefreshToken,
            IpAddress:    HttpContext.Connection.RemoteIpAddress?.ToString());

        var result = await _sender.Send(command, cancellationToken);

        return result.Match(
            onSuccess: () => NoContent(),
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
