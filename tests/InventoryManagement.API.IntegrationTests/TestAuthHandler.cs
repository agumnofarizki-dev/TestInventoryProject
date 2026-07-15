using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace InventoryManagement.API.IntegrationTests;

/// <summary>
/// A no-op authentication handler that automatically authenticates every
/// integration-test request.
///
/// <para>
/// The production app uses a FallbackPolicy that requires an authenticated user
/// for all endpoints that do not carry <c>[AllowAnonymous]</c>.  In tests we
/// have no real JWT, so this handler stands in for JWT Bearer, creating a
/// <see cref="ClaimsPrincipal"/> whose claims match <see cref="TestCurrentUser"/>.
/// This satisfies both the HTTP-level authorization middleware (<c>HttpContext.User
/// .Identity.IsAuthenticated == true</c>) and the MediatR <c>AuthorizationBehavior</c>
/// (which reads <see cref="ICurrentUser.IsAuthenticated"/> from the DI-substituted
/// <see cref="TestCurrentUser"/>).
/// </para>
/// </summary>
internal sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    internal const string SchemeName = "Test";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, TestCurrentUser.FixedUserId.ToString()),
            new Claim(ClaimTypes.Name,           "integration-test-user"),
            new Claim(ClaimTypes.Email,          "test@example.com"),
            new Claim(ClaimTypes.Role,           "Admin"),
        };

        var identity  = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket    = new AuthenticationTicket(principal, SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
