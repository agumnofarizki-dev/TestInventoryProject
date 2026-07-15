using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryManagement.API.IntegrationTests;

/// <summary>
/// Spins up the full ASP.NET Core pipeline (routing, middleware, DI) in-process
/// using <see cref="WebApplicationFactory{TEntryPoint}"/> with one change:
/// <see cref="ISender"/> is replaced by an NSubstitute stub so tests control
/// handler outcomes without needing a real database or infrastructure.
///
/// <para>
/// This lets the tests verify:
/// <list type="bullet">
///   <item>Route resolution (<c>POST /api/v1/products</c> hits the right action).</item>
///   <item>JSON deserialization of the request body.</item>
///   <item>Status-code mapping (201, 400, 404, 409, 422).</item>
///   <item>RFC 7807 ProblemDetails shape for every failure type.</item>
///   <item>Location header on 201 Created.</item>
/// </list>
/// </para>
///
/// <para>
/// The same <see cref="Sender"/> instance is reused across all tests in a fixture.
/// Each test must configure the stub before acting; NSubstitute's last-wins
/// semantics mean a new <c>.Returns(...)</c> call overrides any prior setup.
/// </para>
/// </summary>
public sealed class ApiWebApplicationFactory : WebApplicationFactory<Program>
{
    /// <summary>
    /// Shared ISender stub. Configure per-test with NSubstitute <c>.Returns(...)</c>.
    /// </summary>
    public ISender Sender { get; } = Substitute.For<ISender>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" environment skips dev-only middleware (Swagger, etc.)
        // without affecting the production middleware pipeline.
        builder.UseEnvironment("Testing");

        // ConfigureTestServices runs AFTER Program.cs DI setup, so our
        // singleton wins when the DI container resolves ISender.
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(Sender);

            // Override the JWT Bearer default with a no-op handler so the
            // FallbackPolicy (RequireAuthenticatedUser) is satisfied in tests.
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                options.DefaultChallengeScheme    = TestAuthHandler.SchemeName;
                options.DefaultScheme             = TestAuthHandler.SchemeName;
            })
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                TestAuthHandler.SchemeName, _ => { });
        });
    }
}
