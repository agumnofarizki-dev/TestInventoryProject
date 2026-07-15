namespace InventoryManagement.Application.Features.Authentication.Login;

/// <summary>
/// HTTP request body for <c>POST /api/v1/auth/login</c>.
/// Bound from the JSON body by <c>AuthController.Login</c>.
/// </summary>
/// <param name="UsernameOrEmail">
/// The user's username (login name) or email address.
/// Both forms are accepted; the handler normalises and looks up either field.
/// </param>
/// <param name="Password">The plaintext password. Never logged or persisted.</param>
/// <param name="DeviceName">
/// Optional human-readable label for the device initiating login
/// (e.g. <c>"iPhone 16 Pro"</c>, <c>"Chrome on macOS"</c>).
/// Stored on the refresh token record to allow per-device session management.
/// </param>
public sealed record LoginRequest(
    string  UsernameOrEmail,
    string  Password,
    string? DeviceName = null
);
