using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Authentication.RefreshToken;

/// <summary>
/// MediatR command for the Refresh Token use case.
/// Does NOT implement <see cref="IAuthorizedRequest"/> — callers present the
/// refresh token as proof of identity, not a JWT bearer token.
/// </summary>
public sealed record RefreshTokenCommand(
    string  RefreshToken,
    string? IpAddress,
    string? UserAgent
) : ICommand<RefreshTokenResponse>;
