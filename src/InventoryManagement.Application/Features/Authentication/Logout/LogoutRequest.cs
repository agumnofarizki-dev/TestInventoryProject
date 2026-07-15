namespace InventoryManagement.Application.Features.Authentication.Logout;

/// <summary>
/// HTTP request body for <c>POST /api/v1/auth/logout</c>.
/// </summary>
/// <param name="RefreshToken">
/// The refresh token to revoke. Providing the refresh token as proof of
/// session ownership avoids the need for a separate lookup by device.
/// The endpoint always returns <c>204 No Content</c> regardless of whether the
/// token exists, to prevent token-existence enumeration.
/// </param>
public sealed record LogoutRequest(string RefreshToken);
