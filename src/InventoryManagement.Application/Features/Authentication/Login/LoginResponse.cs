namespace InventoryManagement.Application.Features.Authentication.Login;

/// <summary>
/// Payload returned by a successful <c>POST /api/v1/auth/login</c>.
///
/// <para>
/// The caller should:
/// <list type="number">
///   <item>Store <see cref="AccessToken"/> in memory (never in localStorage — XSS risk).</item>
///   <item>Store <see cref="RefreshToken"/> in an <c>HttpOnly</c> cookie or secure storage.</item>
///   <item>Re-authenticate using <c>POST /api/v1/auth/refresh</c> before
///         <see cref="AccessTokenExpiry"/>.</item>
/// </list>
/// </para>
/// </summary>
/// <param name="AccessToken">Signed JWT access token. Include as <c>Authorization: Bearer &lt;token&gt;</c>.</param>
/// <param name="AccessTokenExpiry">UTC timestamp when the access token expires.</param>
/// <param name="RefreshToken">Opaque, high-entropy refresh token for session rotation.</param>
/// <param name="RefreshTokenExpiry">UTC timestamp when the refresh token expires.</param>
/// <param name="UserId">The authenticated user's unique identifier.</param>
/// <param name="UserName">The authenticated user's login name.</param>
/// <param name="Email">The authenticated user's email address.</param>
/// <param name="FullName">The authenticated user's display name (FirstName + LastName).</param>
/// <param name="Roles">All roles currently assigned to the user.</param>
public sealed record LoginResponse(
    string               AccessToken,
    DateTime             AccessTokenExpiry,
    string               RefreshToken,
    DateTime             RefreshTokenExpiry,
    Guid                 UserId,
    string               UserName,
    string               Email,
    string               FullName,
    IReadOnlyList<string> Roles
);
