using System.Security.Claims;
using InventoryManagement.Application.Interfaces;
using Microsoft.AspNetCore.Http;

namespace InventoryManagement.Infrastructure.CurrentUser;

/// <summary>
/// Reads the authenticated user's identity from the active HTTP request's
/// <see cref="ClaimsPrincipal"/> and exposes it as <see cref="ICurrentUser"/>.
///
/// <para>
/// Registered as <em>Scoped</em> — tied to the HTTP request lifetime so that
/// each request gets its own instance reading its own <see cref="ClaimsPrincipal"/>.
/// A singleton would be incorrect because it would cache one user's claims for
/// the lifetime of the process.
/// </para>
///
/// <para>
/// Claim names read from the JWT (written by <c>JwtTokenGenerator</c>):
/// <list type="bullet">
///   <item><see cref="ClaimTypes.NameIdentifier"/> → <see cref="UserId"/></item>
///   <item><see cref="ClaimTypes.Name"/>           → <see cref="UserName"/></item>
///   <item><see cref="ClaimTypes.Email"/>          → <see cref="Email"/></item>
///   <item><see cref="ClaimTypes.Role"/>           → <see cref="Roles"/> (one per role)</item>
/// </list>
/// </para>
/// </summary>
public sealed class CurrentUserService : ICurrentUser
{
    private readonly ClaimsPrincipal? _principal;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
        => _principal = httpContextAccessor.HttpContext?.User;

    /// <inheritdoc/>
    public Guid? UserId
    {
        get
        {
            var value = _principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    /// <inheritdoc/>
    public string? UserName => _principal?.FindFirstValue(ClaimTypes.Name);

    /// <inheritdoc/>
    public string? Email => _principal?.FindFirstValue(ClaimTypes.Email);

    /// <inheritdoc/>
    public IReadOnlyList<string> Roles =>
        _principal?
            .FindAll(ClaimTypes.Role)
            .Select(c => c.Value)
            .ToList()
        ?? [];

    /// <inheritdoc/>
    public bool IsAuthenticated => _principal?.Identity?.IsAuthenticated is true;

    /// <inheritdoc/>
    public bool IsInRole(string role) =>
        _principal?.IsInRole(role) is true;
}
