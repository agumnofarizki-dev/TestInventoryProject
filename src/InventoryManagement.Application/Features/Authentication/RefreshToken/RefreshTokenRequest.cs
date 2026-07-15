namespace InventoryManagement.Application.Features.Authentication.RefreshToken;

/// <summary>
/// HTTP request body for <c>POST /api/v1/auth/refresh-token</c>.
/// </summary>
/// <param name="RefreshToken">The opaque refresh token received from a previous login or refresh.</param>
public sealed record RefreshTokenRequest(string RefreshToken);
