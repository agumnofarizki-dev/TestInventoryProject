namespace InventoryManagement.Application.Common.Authentication;

/// <summary>
/// Strongly-typed result returned after a successful authentication or token-refresh
/// operation. Encapsulates every piece of information the caller needs to start a
/// session without exposing any JWT or Identity implementation detail.
///
/// <para>
/// Returned by <see cref="ITokenService.AuthenticateAsync"/> so that handlers
/// never depend on JWT-specific types or ASP.NET Core Identity types.
/// </para>
///
/// <para>
/// Future OAuth 2.0 / OIDC implementations return the same record type — callers
/// require no changes regardless of the token scheme in use.
/// </para>
/// </summary>
/// <param name="AccessToken">
/// The signed access token string. In the default implementation this is a compact
/// JWT, but callers must treat it as an opaque bearer credential.
/// </param>
/// <param name="RefreshToken">
/// Opaque, high-entropy refresh token. Store server-side and transmit to clients
/// only over TLS (preferably in an HttpOnly cookie). Never log this value.
/// </param>
/// <param name="TokenType">
/// The token scheme — always <c>"Bearer"</c> currently. Kept as a field so that
/// future DPoP or MAC token schemes require no interface change.
/// </param>
/// <param name="ExpiresAt">UTC timestamp when the access token ceases to be valid.</param>
/// <param name="RefreshTokenExpiresAt">UTC timestamp when the refresh token expires.</param>
/// <param name="User">
/// The authenticated user's identity information, expressed as the
/// application-layer <see cref="AuthenticatedUser"/> POCO — never as an
/// <c>ApplicationUser</c> or <c>IdentityUser</c>.
/// </param>
public sealed record AuthenticationResult(
    string            AccessToken,
    string            RefreshToken,
    string            TokenType,
    DateTime          ExpiresAt,
    DateTime          RefreshTokenExpiresAt,
    AuthenticatedUser User
);
