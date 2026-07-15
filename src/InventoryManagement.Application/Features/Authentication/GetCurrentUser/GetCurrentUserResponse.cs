namespace InventoryManagement.Application.Features.Authentication.GetCurrentUser;

/// <summary>
/// Profile data returned by <c>GET /api/v1/auth/me</c>.
/// </summary>
/// <param name="UserId">The authenticated user's unique identifier.</param>
/// <param name="UserName">The authenticated user's login name.</param>
/// <param name="FullName">The authenticated user's display name (FirstName + LastName).</param>
/// <param name="Email">The authenticated user's email address.</param>
/// <param name="Roles">All roles currently assigned to the user.</param>
public sealed record GetCurrentUserResponse(
    Guid                  UserId,
    string                UserName,
    string                FullName,
    string                Email,
    IReadOnlyList<string> Roles
);
