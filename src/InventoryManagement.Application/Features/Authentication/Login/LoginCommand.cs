using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Authentication.Login;

/// <summary>
/// MediatR command for the Login use case.
///
/// <para>
/// Does NOT implement <see cref="IAuthorizedRequest"/> — login is the
/// public entry point; it must be accessible to unauthenticated callers.
/// </para>
///
/// <para>
/// The <see cref="Password"/> field is intentionally excluded from
/// <c>ToString()</c> (via the explicit override below) so that the logging
/// pipeline cannot accidentally emit it in structured logs.
/// </para>
/// </summary>
public sealed record LoginCommand(
    string  UsernameOrEmail,
    string  Password,
    string? DeviceName,
    string? IpAddress,
    string? UserAgent
) : ICommand<LoginResponse>
{
    /// <summary>
    /// Safe representation — password is redacted so it can never appear in logs.
    /// </summary>
    public override string ToString() =>
        $"LoginCommand {{ UsernameOrEmail = {UsernameOrEmail}, DeviceName = {DeviceName} }}";
}
