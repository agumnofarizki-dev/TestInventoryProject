namespace InventoryManagement.Application.Common.Authentication;

/// <summary>
/// The result of a structural refresh-token validation performed by
/// <see cref="ITokenService.ValidateRefreshTokenAsync"/>.
///
/// <para>
/// This record deliberately contains no JWT types, no Identity types, and no
/// database-level revocation information — those concerns belong to the handler
/// that orchestrates the full refresh flow.
/// </para>
///
/// <para>
/// <see cref="IsValid"/> indicates whether the token passes <em>structural</em>
/// checks (non-empty, valid encoding, sufficient entropy). A structurally valid
/// token may still be expired or revoked — the caller must perform the database
/// lookup separately.
/// </para>
/// </summary>
/// <param name="IsValid"><c>true</c> when the token passes all structural checks.</param>
/// <param name="UserId">
/// Reserved for future use (e.g., when the token is a signed JWT that embeds the
/// user ID). Always <c>null</c> in the current opaque-token implementation.
/// </param>
/// <param name="Reason">
/// Human-readable explanation of why validation failed. <c>null</c> when
/// <see cref="IsValid"/> is <c>true</c>.
/// </param>
public sealed record TokenValidationResult(
    bool    IsValid,
    Guid?   UserId = null,
    string? Reason = null
);
