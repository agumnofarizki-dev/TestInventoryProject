namespace InventoryManagement.Application.Common.Authentication;

/// <summary>
/// Lightweight representation of an authenticated user as seen from the
/// token-service layer — carries only the claims needed for token issuance
/// without exposing the full domain entity.
///
/// <para>
/// Intended for use by future <see cref="ITokenService"/> overloads that
/// accept a claims-only model instead of <c>ApplicationUser</c>, enabling
/// token generation without a database round-trip (e.g. when validating an
/// existing token and issuing a short-lived replacement).
/// </para>
/// </summary>
/// <param name="UserId">The user's unique identifier, written into the <c>sub</c> claim.</param>
/// <param name="UserName">The login name, written into <c>ClaimTypes.Name</c>.</param>
/// <param name="Email">The email address, written into <c>ClaimTypes.Email</c>.</param>
/// <param name="FullName">Display name, written into <c>given_name</c>.</param>
/// <param name="Roles">Role names, each written as a separate <c>ClaimTypes.Role</c> claim.</param>
public sealed record AuthenticatedUser(
    Guid                  UserId,
    string                UserName,
    string                Email,
    string                FullName,
    IReadOnlyList<string> Roles
);
