namespace InventoryManagement.Application.Features.Authentication.RefreshToken;

/// <summary>
/// Payload returned by a successful <c>POST /api/v1/auth/refresh-token</c>.
/// Mirrors the shape of <see cref="Login.LoginResponse"/> so the client can
/// apply the same update logic for both flows.
/// </summary>
/// <param name="AccessToken">New signed JWT access token.</param>
/// <param name="AccessTokenExpiry">UTC timestamp when the new access token expires.</param>
/// <param name="RefreshToken">New opaque refresh token — the old one is now revoked.</param>
/// <param name="RefreshTokenExpiry">UTC timestamp when the new refresh token expires.</param>
public sealed record RefreshTokenResponse(
    string   AccessToken,
    DateTime AccessTokenExpiry,
    string   RefreshToken,
    DateTime RefreshTokenExpiry
);
