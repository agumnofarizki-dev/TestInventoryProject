using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Authentication.GetCurrentUser;
using InventoryManagement.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/auth/me</c>.
///
/// <para>
/// The factory stubs <see cref="RealPipelineWebApplicationFactory.TestCurrentUser"/>
/// with <c>FixedUserId = aaaa…</c>. A user with that exact Id is created during
/// <see cref="InitializeAsync"/> so the handler can look it up from the DB.
/// </para>
/// </summary>
public sealed class GetCurrentUserEndpointTests : IAsyncLifetime
{
    private const string Endpoint = "/api/v1/auth/me";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    private static readonly JsonSerializerOptions JsonOptions =
        new() { PropertyNameCaseInsensitive = true };

    public GetCurrentUserEndpointTests()
    {
        _factory = new RealPipelineWebApplicationFactory();
        _client  = _factory.CreateClient();
    }

    public async Task InitializeAsync()
    {
        // Seed a user whose Id matches TestCurrentUser.FixedUserId so the handler
        // can resolve it from the DB using ICurrentUser.UserId.
        await using var scope   = _factory.Services.CreateAsyncScope();
        var userManager         = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = new ApplicationUser("John", "Doe", "john.doe@example.com", null, DateTime.UtcNow);

        // Override the auto-generated Id to match the test stub.
        typeof(Microsoft.AspNetCore.Identity.IdentityUser<Guid>)
            .GetProperty(nameof(ApplicationUser.Id))
            ?.SetValue(user, TestCurrentUser.FixedUserId);

        await userManager.CreateAsync(user, "SeedPass123!");
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    // ── 200 OK ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_AuthenticatedUser_Returns200Ok()
    {
        var response = await _client.GetAsync(Endpoint);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Get_AuthenticatedUser_ReturnsCorrectProfile()
    {
        var response = await _client.GetAsync(Endpoint);
        var body     = await response.Content.ReadFromJsonAsync<GetCurrentUserResponse>(JsonOptions);

        body.Should().NotBeNull();
        body!.UserId.Should().Be(TestCurrentUser.FixedUserId);
        body.FullName.Should().Be("John Doe");
        body.Email.Should().Be("john.doe@example.com");
    }

    [Fact]
    public async Task Get_AuthenticatedUser_ReturnsNonEmptyUserId()
    {
        var response = await _client.GetAsync(Endpoint);
        var body     = await response.Content.ReadFromJsonAsync<GetCurrentUserResponse>(JsonOptions);

        body!.UserId.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task Get_AuthenticatedUser_ReturnsRolesFromCurrentUser()
    {
        // TestCurrentUser returns an empty roles list.
        var response = await _client.GetAsync(Endpoint);
        var body     = await response.Content.ReadFromJsonAsync<GetCurrentUserResponse>(JsonOptions);

        // Roles come from ICurrentUser (the test stub), not the DB.
        body!.Roles.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_ReturnsCorrectShape()
    {
        var response = await _client.GetAsync(Endpoint);
        var json     = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);

        doc.RootElement.TryGetProperty("userId",   out _).Should().BeTrue();
        doc.RootElement.TryGetProperty("userName", out _).Should().BeTrue();
        doc.RootElement.TryGetProperty("fullName", out _).Should().BeTrue();
        doc.RootElement.TryGetProperty("email",    out _).Should().BeTrue();
        doc.RootElement.TryGetProperty("roles",    out _).Should().BeTrue();
    }
}
