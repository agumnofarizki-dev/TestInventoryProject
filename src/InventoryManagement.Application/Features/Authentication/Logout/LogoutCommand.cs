using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Authentication.Logout;

/// <summary>
/// MediatR command for the Logout use case.
///
/// <para>
/// Does NOT implement <see cref="IAuthorizedRequest"/> — the refresh token is
/// the credential that proves session ownership. Requiring a valid JWT as well
/// would prevent users from logging out after their short-lived access token
/// has expired.
/// </para>
/// </summary>
public sealed record LogoutCommand(
    string  RefreshToken,
    string? IpAddress
) : ICommand;
