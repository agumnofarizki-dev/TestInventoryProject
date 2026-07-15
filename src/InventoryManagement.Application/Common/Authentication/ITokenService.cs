namespace InventoryManagement.Application.Common.Authentication;

/// <summary>
/// Application-layer abstraction for all token-lifecycle operations.
///
/// <para>
/// <strong>Clean Architecture contract:</strong> Handlers depend on this interface
/// only — never on <c>JwtTokenService</c>, <c>JwtSecurityToken</c>, or any JWT
/// library type. All implementation details (algorithm, key management, token
/// format) are encapsulated inside Infrastructure.
/// </para>
///
/// <para>
/// <strong>Identity isolation:</strong> Every method accepts the
/// application-layer <see cref="AuthenticatedUser"/> POCO, never
/// <c>ApplicationUser</c> or <c>IdentityUser</c>. The handler maps
/// <c>ApplicationUser → AuthenticatedUser</c> before calling this service,
/// ensuring the token service has zero coupling to ASP.NET Core Identity.
/// </para>
///
/// <para>
/// <strong>Extensibility:</strong> The interface is intentionally
/// implementation-agnostic. Future providers — PASETO, opaque tokens, or an
/// external OAuth 2.0 / OpenID Connect authorization server — can be substituted
/// via DI re-registration without touching any handler or domain code.
/// </para>
///
/// <para>
/// <strong>Async design:</strong> All methods that may perform I/O (e.g., fetching
/// signing keys from a remote JWKS endpoint or a cloud key vault) are declared
/// async, preventing a breaking interface change when real async I/O becomes
/// necessary.
/// </para>
/// </summary>
public interface ITokenService
{
    /// <summary>
    /// Issues a new access token and a new refresh token for the given authenticated
    /// user. Encapsulates both token-generation steps so callers never construct
    /// tokens themselves.
    ///
    /// <para>
    /// The returned <see cref="AuthenticationResult"/> contains both tokens, the
    /// token type, expiry timestamps, and the user's identity. Handlers use the
    /// refresh-token value and <c>RefreshTokenExpiresAt</c> to call the domain
    /// aggregate's <c>AddRefreshToken</c> / <c>RotateRefreshToken</c> methods —
    /// they never compute lifetimes from configuration directly.
    /// </para>
    /// </summary>
    /// <param name="user">
    /// Application-layer user model built by mapping from
    /// <c>ApplicationUser</c> after Identity verification. Must not be null.
    /// </param>
    /// <param name="cancellationToken">Propagated to any async key-fetch operations.</param>
    /// <returns>
    /// An <see cref="AuthenticationResult"/> containing the access token, refresh
    /// token, token type, and expiry timestamps.
    /// </returns>
    Task<AuthenticationResult> AuthenticateAsync(
        AuthenticatedUser user,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates the format and structural integrity of a refresh token without
    /// making a database call.
    ///
    /// <para>
    /// This is a lightweight pre-filter that rejects obviously malformed tokens
    /// (null, empty, invalid encoding, insufficient entropy) before the handler
    /// performs the more expensive database revocation and expiry checks.
    /// </para>
    ///
    /// <para>
    /// A <see cref="TokenValidationResult.IsValid"/> result of <c>true</c> does
    /// <em>not</em> imply the token is active — the caller must still verify
    /// against the database.
    /// </para>
    /// </summary>
    /// <param name="refreshToken">The raw refresh token value to inspect.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// A <see cref="TokenValidationResult"/> indicating whether the token passes
    /// structural validation, with an optional reason on failure.
    /// </returns>
    Task<TokenValidationResult> ValidateRefreshTokenAsync(
        string            refreshToken,
        CancellationToken cancellationToken = default);
}

