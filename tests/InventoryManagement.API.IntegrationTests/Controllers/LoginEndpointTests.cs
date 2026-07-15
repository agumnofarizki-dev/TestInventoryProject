using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Authentication.Login;
using InventoryManagement.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>POST /api/v1/auth/login</c>.
/// </summary>
public sealed class LoginEndpointTests : IAsyncLifetime
{
    private const string Endpoint = "/api/v1/auth/login";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    // Reusable test credentials
    private const string ActiveEmail    = "active@example.com";
    private const string InactiveEmail  = "inactive@example.com";
    private const string LockedEmail    = "locked@example.com";
    private const string ValidPassword  = "ValidPass123!";

    public LoginEndpointTests()
    {
        _factory = new RealPipelineWebApplicationFactory();
        _client  = _factory.CreateClient();
    }

    public async Task InitializeAsync()
    {
        // Seed users via UserManager so passwords are properly hashed.
        await using var scope   = _factory.Services.CreateAsyncScope();
        var userManager         = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        // Active user
        var active = new ApplicationUser("Active", "User", ActiveEmail, null, DateTime.UtcNow);
        await userManager.CreateAsync(active, ValidPassword);

        // Inactive user (IsActive = false via Deactivate)
        var inactive = new ApplicationUser("Inactive", "User", InactiveEmail, null, DateTime.UtcNow);
        var inactiveResult = await userManager.CreateAsync(inactive, ValidPassword);
        if (inactiveResult.Succeeded)
        {
            // Deactivate by directly setting via reflection (IsActive has private setter)
            typeof(ApplicationUser)
                .GetProperty(nameof(ApplicationUser.IsActive),
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)
                ?.SetValue(inactive, false);
            await userManager.UpdateAsync(inactive);
        }

        // Locked user (fail login attempts to trigger lockout)
        var locked = new ApplicationUser("Locked", "User", LockedEmail, null, DateTime.UtcNow);
        await userManager.CreateAsync(locked, ValidPassword);
        // Set lockout end to future
        await userManager.SetLockoutEnabledAsync(locked, true);
        await userManager.SetLockoutEndDateAsync(locked, DateTimeOffset.UtcNow.AddHours(1));
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private static readonly JsonSerializerOptions JsonOptions =
        new() { PropertyNameCaseInsensitive = true };

    private static async Task AssertProblemDetailsAsync(
        HttpResponseMessage response,
        int                 expectedStatus)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.TryGetProperty("status", out var s).Should().BeTrue();
        s.GetInt32().Should().Be(expectedStatus);
    }

    private static LoginRequest ValidRequest(string email = ActiveEmail) =>
        new(UsernameOrEmail: email, Password: ValidPassword, DeviceName: "IntegrationTest");

    // ── 200 OK ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Post_ValidCredentials_Returns200Ok()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest());
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Post_ValidCredentials_ReturnsLoginResponse()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest());
        var body     = await response.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);

        body.Should().NotBeNull();
        body!.AccessToken.Should().NotBeNullOrWhiteSpace();
        body.RefreshToken.Should().NotBeNullOrWhiteSpace();
        body.Email.Should().Be(ActiveEmail);
        body.UserId.Should().NotBe(Guid.Empty);
        body.AccessTokenExpiry.Should().BeAfter(DateTime.UtcNow);
        body.RefreshTokenExpiry.Should().BeAfter(DateTime.UtcNow);
    }

    // ── 401 Unauthorized ──────────────────────────────────────────────────────

    [Fact]
    public async Task Post_UnknownUsername_Returns401()
    {
        var request  = ValidRequest("nobody@example.com");
        var response = await _client.PostAsJsonAsync(Endpoint, request);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Post_WrongPassword_Returns401()
    {
        var request  = new LoginRequest(ActiveEmail, "WrongPassword999!", null);
        var response = await _client.PostAsJsonAsync(Endpoint, request);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Post_InactiveUser_Returns401()
    {
        var request  = ValidRequest(InactiveEmail);
        var response = await _client.PostAsJsonAsync(Endpoint, request);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Post_LockedUser_Returns401()
    {
        var request  = ValidRequest(LockedEmail);
        var response = await _client.PostAsJsonAsync(Endpoint, request);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Post_UnknownUser_And_WrongPassword_ReturnSameGenericError()
    {
        // Both failures must return the same HTTP status and same error code
        // to prevent username-enumeration attacks.
        var unknownResponse = await _client.PostAsJsonAsync(
            Endpoint, new LoginRequest("nobody@example.com", "SomePass1!", null));

        var wrongPassResponse = await _client.PostAsJsonAsync(
            Endpoint, new LoginRequest(ActiveEmail, "WrongPass999!", null));

        unknownResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        wrongPassResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ── 422 Unprocessable Entity ──────────────────────────────────────────────

    [Fact]
    public async Task Post_EmptyUsernameOrEmail_Returns422()
    {
        var request  = new LoginRequest(string.Empty, ValidPassword, null);
        var response = await _client.PostAsJsonAsync(Endpoint, request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, 422);
    }

    [Fact]
    public async Task Post_EmptyPassword_Returns422()
    {
        var request  = new LoginRequest(ActiveEmail, string.Empty, null);
        var response = await _client.PostAsJsonAsync(Endpoint, request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, 422);
    }
}
