using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Authentication.GetCurrentUser;

/// <summary>
/// MediatR query for <c>GET /api/v1/auth/me</c>.
/// Implements <see cref="IAuthorizedRequest"/> — only authenticated callers may
/// retrieve their profile.
/// </summary>
public sealed record GetCurrentUserQuery : IQuery<GetCurrentUserResponse>, IAuthorizedRequest;
