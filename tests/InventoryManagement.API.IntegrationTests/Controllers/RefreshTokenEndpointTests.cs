using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Authentication.Login;
using InventoryManagement.Application.Features.Authentication.RefreshToken;
using InventoryManagement.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>POST /api/v1/auth/refresh-token</c>.
/// Users are seeded via <see cref="UserManager{TUser}"/> so passwords and
/// the Identity lockout infrastructure are properly initialised.
/// </summary>
public sealed class RefreshTokenEndpointTests : IAsyncLifetime
{
    private const string LoginEndpoint   = "/api/v1/auth/login";
    private const string RefreshEndpoint = "/api/v1/auth/refresh-token";

    private const string TestEmail    = "refresh-test@example.com";
    private const string TestPassword = "ValidPass123!";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    private static readonly JsonSerializerOptions JsonOptions =
        new() { PropertyNameCaseInsensitive = true };

    public RefreshTokenEndpointTests()
    {
        _factory = new RealPipelineWebApplicationFactory();
        _client  = _factory.CreateClient();
    }

    public async Task InitializeAsync()
    {
        await using var scope   = _factory.Services.CreateAsyncScope();
        var userManager         = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = new ApplicationUser("Refresh", "Tester", TestEmail, null, DateTime.UtcNow);
        await userManager.CreateAsync(user, TestPassword);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Performs a full login and returns the refresh token from the response.
    /// </summary>
    private async Task<(string AccessToken, string RefreshToken)> LoginAsync(
        string email    = TestEmail,
        string password = TestPassword)
    {
        var loginRequest = new LoginRequest(email, password, null);
        var response     = await _client.PostAsJsonAsync(LoginEndpoint, loginRequest);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);
        return (body!.AccessToken, body.RefreshToken);
    }

    private static async Task AssertProblemDetailsAsync(
        HttpResponseMessage response,
        int                 expectedStatus)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.TryGetProperty("status", out var s).Should().BeTrue();
        s.GetInt32().Should().Be(expectedStatus);
    }

    // ── 200 OK ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Post_ValidRefreshToken_Returns200Ok()
    {
        var (_, refreshToken) = await LoginAsync();

        var response = await _client.PostAsJsonAsync(
            RefreshEndpoint, new RefreshTokenRequest(refreshToken));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Post_ValidRefreshToken_ReturnsNewTokenPair()
    {
        var (_, oldRefreshToken) = await LoginAsync();

        var response = await _client.PostAsJsonAsync(
            RefreshEndpoint, new RefreshTokenRequest(oldRefreshToken));

        var body = await response.Content.ReadFromJsonAsync<RefreshTokenResponse>(JsonOptions);

        body.Should().NotBeNull();
        body!.AccessToken.Should().NotBeNullOrWhiteSpace();
        body.RefreshToken.Should().NotBeNullOrWhiteSpace();
        // The new refresh token must be different from the old one (rotation).
        body.RefreshToken.Should().NotBe(oldRefreshToken);
        body.AccessTokenExpiry.Should().BeAfter(DateTime.UtcNow);
        body.RefreshTokenExpiry.Should().BeAfter(DateTime.UtcNow);
    }

    [Fact]
    public async Task Post_RotatedToken_CanBeUsedOnce()
    {
        // First rotation — should succeed.
        var (_, refreshToken) = await LoginAsync();
        var firstResponse     = await _client.PostAsJsonAsync(
            RefreshEndpoint, new RefreshTokenRequest(refreshToken));
        firstResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Use the new token from the first rotation for a second rotation.
        var firstBody     = await firstResponse.Content.ReadFromJsonAsync<RefreshTokenResponse>(JsonOptions);
        var secondResponse = await _client.PostAsJsonAsync(
            RefreshEndpoint, new RefreshTokenRequest(firstBody!.RefreshToken));
        secondResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ── 401 Unauthorized — invalid / revoked / replayed ───────────────────────

    [Fact]
    public async Task Post_UnknownToken_Returns401()
    {
        var response = await _client.PostAsJsonAsync(
            RefreshEndpoint, new RefreshTokenRequest("completely-unknown-token-value"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        await AssertProblemDetailsAsync(response, 401);
    }

    [Fact]
    public async Task Post_AlreadyRotatedToken_Returns401_ReplayAttack()
    {
        // Login → rotate once → try to reuse the original token.
        var (_, originalToken) = await LoginAsync();

        var firstResponse = await _client.PostAsJsonAsync(
            RefreshEndpoint, new RefreshTokenRequest(originalToken));
        firstResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Replay: present the already-rotated token again.
        var replayResponse = await _client.PostAsJsonAsync(
            RefreshEndpoint, new RefreshTokenRequest(originalToken));

        replayResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        await AssertProblemDetailsAsync(replayResponse, 401);
    }

    [Fact]
    public async Task Post_ReplayDetected_RevokesSubsequentTokens()
    {
        // Login → rotate once → replay original → try to use the rotated token.
        var (_, originalToken) = await LoginAsync();

        var firstRotation = await _client.PostAsJsonAsync(
            RefreshEndpoint, new RefreshTokenRequest(originalToken));
        var firstBody = await firstRotation.Content
            .ReadFromJsonAsync<RefreshTokenResponse>(JsonOptions);

        // Replay the original (triggers family revocation).
        await _client.PostAsJsonAsync(RefreshEndpoint, new RefreshTokenRequest(originalToken));

        // The rotated token from the first rotation should now also be invalid.
        var secondTryResponse = await _client.PostAsJsonAsync(
            RefreshEndpoint, new RefreshTokenRequest(firstBody!.RefreshToken));

        secondTryResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ── 422 Unprocessable Entity ──────────────────────────────────────────────

    [Fact]
    public async Task Post_EmptyRefreshToken_Returns422()
    {
        var response = await _client.PostAsJsonAsync(
            RefreshEndpoint, new RefreshTokenRequest(string.Empty));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, 422);
    }

    [Fact]
    public async Task Post_RefreshTokenTooLong_Returns422()
    {
        var longToken = new string('t', 513);
        var response  = await _client.PostAsJsonAsync(
            RefreshEndpoint, new RefreshTokenRequest(longToken));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, 422);
    }
}
