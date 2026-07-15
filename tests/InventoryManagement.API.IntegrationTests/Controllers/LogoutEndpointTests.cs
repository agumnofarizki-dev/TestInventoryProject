using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Authentication.Login;
using InventoryManagement.Application.Features.Authentication.Logout;
using InventoryManagement.Application.Features.Authentication.RefreshToken;
using InventoryManagement.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>POST /api/v1/auth/logout</c>.
/// </summary>
public sealed class LogoutEndpointTests : IAsyncLifetime
{
    private const string LoginEndpoint   = "/api/v1/auth/login";
    private const string RefreshEndpoint = "/api/v1/auth/refresh-token";
    private const string LogoutEndpoint  = "/api/v1/auth/logout";

    private const string TestEmail    = "logout-test@example.com";
    private const string TestPassword = "ValidPass123!";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    private static readonly JsonSerializerOptions JsonOptions =
        new() { PropertyNameCaseInsensitive = true };

    public LogoutEndpointTests()
    {
        _factory = new RealPipelineWebApplicationFactory();
        _client  = _factory.CreateClient();
    }

    public async Task InitializeAsync()
    {
        await using var scope   = _factory.Services.CreateAsyncScope();
        var userManager         = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = new ApplicationUser("Logout", "Tester", TestEmail, null, DateTime.UtcNow);
        await userManager.CreateAsync(user, TestPassword);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private async Task<(string AccessToken, string RefreshToken)> LoginAsync()
    {
        var response = await _client.PostAsJsonAsync(
            LoginEndpoint, new LoginRequest(TestEmail, TestPassword, null));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);
        return (body!.AccessToken, body.RefreshToken);
    }

    private static async Task AssertProblemDetailsAsync(
        HttpResponseMessage response, int expectedStatus)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.TryGetProperty("status", out var s).Should().BeTrue();
        s.GetInt32().Should().Be(expectedStatus);
    }

    // ── 204 No Content ────────────────────────────────────────────────────────

    [Fact]
    public async Task Post_ValidRefreshToken_Returns204NoContent()
    {
        var (_, refreshToken) = await LoginAsync();

        var response = await _client.PostAsJsonAsync(
            LogoutEndpoint, new LogoutRequest(refreshToken));

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Post_UnknownToken_Returns204NoContent()
    {
        // Logout with an unknown token must still succeed silently (no enumeration).
        var response = await _client.PostAsJsonAsync(
            LogoutEndpoint, new LogoutRequest("completely-unknown-token-value"));

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Post_AlreadyRevokedToken_Returns204NoContent_Idempotent()
    {
        var (_, refreshToken) = await LoginAsync();

        // First logout — revokes the token.
        var first = await _client.PostAsJsonAsync(
            LogoutEndpoint, new LogoutRequest(refreshToken));
        first.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Second logout with the same token — must still return 204 (idempotent).
        var second = await _client.PostAsJsonAsync(
            LogoutEndpoint, new LogoutRequest(refreshToken));
        second.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Post_AfterLogout_RefreshTokenIsInvalidated()
    {
        var (_, refreshToken) = await LoginAsync();

        // Logout revokes the refresh token.
        await _client.PostAsJsonAsync(LogoutEndpoint, new LogoutRequest(refreshToken));

        // The revoked token must no longer be accepted by refresh-token endpoint.
        var refreshResponse = await _client.PostAsJsonAsync(
            RefreshEndpoint, new RefreshTokenRequest(refreshToken));

        refreshResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ── 422 Unprocessable Entity ──────────────────────────────────────────────

    [Fact]
    public async Task Post_EmptyRefreshToken_Returns422()
    {
        var response = await _client.PostAsJsonAsync(
            LogoutEndpoint, new LogoutRequest(string.Empty));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, 422);
    }

    [Fact]
    public async Task Post_RefreshTokenTooLong_Returns422()
    {
        var longToken = new string('t', 513);
        var response  = await _client.PostAsJsonAsync(
            LogoutEndpoint, new LogoutRequest(longToken));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, 422);
    }
}
