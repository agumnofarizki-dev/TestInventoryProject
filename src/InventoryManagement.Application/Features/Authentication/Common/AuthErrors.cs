namespace InventoryManagement.Application.Features.Authentication.Common;

/// <summary>
/// Typed <see cref="Application.Common.Error"/> constants for all authentication
/// failure scenarios.
///
/// <para>
/// A single generic <see cref="InvalidCredentials"/> error is used for both
/// "user not found" and "wrong password" so the response body never reveals
/// whether the account exists — a deliberate security measure against
/// username-enumeration attacks.
/// </para>
/// </summary>
public static class AuthErrors
{
    /// <summary>
    /// Returned for any credential mismatch: unknown username/email, wrong
    /// password, or inactive account. The description is intentionally vague.
    /// </summary>
    public static readonly Application.Common.Error InvalidCredentials =
        Application.Common.Error.Unauthorized(
            "Auth.InvalidCredentials",
            "The username or password is incorrect.");

    /// <summary>Returned when the account has been locked due to too many failed attempts.</summary>
    public static readonly Application.Common.Error AccountLocked =
        Application.Common.Error.Unauthorized(
            "Auth.AccountLocked",
            "The account is temporarily locked. Please try again later.");

    /// <summary>
    /// Returned when the refresh token is not found, has already been revoked,
    /// or is expired. The description is intentionally generic to avoid leaking
    /// information about which specific condition triggered the rejection.
    /// </summary>
    public static readonly Application.Common.Error InvalidRefreshToken =
        Application.Common.Error.Unauthorized(
            "Auth.InvalidRefreshToken",
            "The refresh token is invalid or has expired.");

    /// <summary>
    /// Returned when a refresh token that was already rotated is presented again
    /// (replay attack). The entire token family is revoked server-side before
    /// returning this error.
    /// </summary>
    public static readonly Application.Common.Error RefreshTokenReplayDetected =
        Application.Common.Error.Unauthorized(
            "Auth.RefreshTokenReplayDetected",
            "A revoked token was presented. All sessions have been terminated for security.");
}
