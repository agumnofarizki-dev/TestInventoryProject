using InventoryManagement.Domain.Entities;

namespace InventoryManagement.Application.Interfaces;

/// <summary>
/// Application-layer abstraction over ASP.NET Core Identity operations
/// that require <c>UserManager&lt;ApplicationUser&gt;</c> or
/// <c>SignInManager&lt;ApplicationUser&gt;</c>.
///
/// <para>
/// Defined here (Application) so that handlers never depend directly on
/// the Identity infrastructure packages. The concrete implementation lives
/// in <c>Infrastructure/Identity/IdentityService.cs</c>.
/// </para>
/// </summary>
public interface IIdentityService
{
    /// <summary>
    /// Looks up an active user by email address or username (case-insensitive).
    /// Returns <c>null</c> when no match is found.
    /// </summary>
    Task<ApplicationUser?> FindUserAsync(string usernameOrEmail, CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies the plaintext <paramref name="password"/> against the stored hash
    /// using Identity's configured <c>IPasswordHasher</c>.
    /// Returns <c>true</c> when the credentials match.
    /// </summary>
    Task<bool> CheckPasswordAsync(ApplicationUser user, string password);

    /// <summary>
    /// Returns <c>true</c> when the user's account is locked out (failed-attempt
    /// threshold exceeded and lockout window has not elapsed).
    /// </summary>
    Task<bool> IsLockedOutAsync(ApplicationUser user);

    /// <summary>
    /// Returns all role names currently assigned to the user.
    /// Used to embed role claims in the JWT and in the login response.
    /// </summary>
    Task<IReadOnlyList<string>> GetRolesAsync(ApplicationUser user);
}
