using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Integration tests for the three health-check endpoints.
///
/// <list type="bullet">
///   <item><c>GET /health</c>       — overall: all checks, JSON body.</item>
///   <item><c>GET /health/live</c>  — liveness: process is running (no I/O).</item>
///   <item><c>GET /health/ready</c> — readiness: PostgreSQL and Redis reachable.</item>
/// </list>
///
/// All tests use <see cref="HealthCheckWebApplicationFactory"/> which replaces the
/// real NpgSql and Redis health checks with <see cref="StaticHealthCheck"/>
/// instances. This removes the need for a running PostgreSQL or Redis instance
/// and makes each scenario deterministic and fast.
/// </summary>
public sealed class HealthCheckEndpointTests
{
    // ── JSON deserialization options (matches the camelCase response writer) ──
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);   // PropertyNameCaseInsensitive = true, CamelCase

    // ── Helper ────────────────────────────────────────────────────────────────

    private static HttpClient CreateClient(
        HealthStatus postgres = HealthStatus.Healthy,
        HealthStatus redis    = HealthStatus.Healthy)
        => new HealthCheckWebApplicationFactory(postgres, redis).CreateClient();

    // ── Liveness: GET /health/live ────────────────────────────────────────────

    /// <summary>
    /// Liveness must always return 200 OK regardless of what other dependencies
    /// are doing. It only verifies that the process is responding.
    /// </summary>
    [Fact]
    public async Task Liveness_ReturnsOk_WhenAllDependenciesAreUnhealthy()
    {
        using var client = CreateClient(
            postgres: HealthStatus.Unhealthy,
            redis:    HealthStatus.Unhealthy);

        var response = await client.GetAsync("/health/live");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Liveness_ReturnsOk_WhenAllDependenciesAreHealthy()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/health/live");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Liveness_ReturnsJsonContentType()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/health/live");

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
    }

    [Fact]
    public async Task Liveness_ResponseContainsSelfCheckOnly()
    {
        using var client = CreateClient();

        var body = await ReadHealthReport(client, "/health/live");

        body.Status.Should().Be("Healthy");
        body.Checks.Should().HaveCount(1);
        body.Checks[0].Name.Should().Be("self");
        body.Checks[0].Status.Should().Be("Healthy");
        body.Checks[0].Description.Should().Be("Application process is running.");
    }

    // ── Readiness: GET /health/ready ──────────────────────────────────────────

    [Fact]
    public async Task Readiness_ReturnsOk_WhenBothDependenciesAreHealthy()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Readiness_ReturnsServiceUnavailable_WhenPostgresIsUnhealthy()
    {
        using var client = CreateClient(postgres: HealthStatus.Unhealthy);

        var response = await client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Readiness_ReturnsServiceUnavailable_WhenRedisIsUnhealthy()
    {
        using var client = CreateClient(redis: HealthStatus.Unhealthy);

        var response = await client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Readiness_ReturnsServiceUnavailable_WhenBothDependenciesAreUnhealthy()
    {
        using var client = CreateClient(
            postgres: HealthStatus.Unhealthy,
            redis:    HealthStatus.Unhealthy);

        var response = await client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Readiness_ResponseContainsDatabaseAndCacheChecksOnly()
    {
        using var client = CreateClient();

        var body = await ReadHealthReport(client, "/health/ready");

        // Only "ready"-tagged checks (postgresql + redis). "self" is excluded.
        body.Checks.Should().HaveCount(2);
        body.Checks.Should().ContainSingle(c => c.Name == "postgresql");
        body.Checks.Should().ContainSingle(c => c.Name == "redis");
        body.Checks.Should().NotContain(c => c.Name == "self");
    }

    [Fact]
    public async Task Readiness_ReturnsJsonContentType()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/health/ready");

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
    }

    // ── Overall: GET /health ──────────────────────────────────────────────────

    [Fact]
    public async Task Overall_ReturnsOk_WhenAllChecksAreHealthy()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Overall_ReturnsServiceUnavailable_WhenPostgresIsUnhealthy()
    {
        using var client = CreateClient(postgres: HealthStatus.Unhealthy);

        var response = await client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Overall_ReturnsServiceUnavailable_WhenRedisIsUnhealthy()
    {
        using var client = CreateClient(redis: HealthStatus.Unhealthy);

        var response = await client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Overall_ReturnsJsonContentType()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/health");

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
    }

    [Fact]
    public async Task Overall_ResponseContainsAllThreeChecks()
    {
        using var client = CreateClient();

        var body = await ReadHealthReport(client, "/health");

        body.Status.Should().Be("Healthy");
        body.Checks.Should().HaveCount(3);
        body.Checks.Should().ContainSingle(c => c.Name == "self");
        body.Checks.Should().ContainSingle(c => c.Name == "postgresql");
        body.Checks.Should().ContainSingle(c => c.Name == "redis");
    }

    [Fact]
    public async Task Overall_EachCheckHasNameStatusAndDuration()
    {
        using var client = CreateClient();

        var body = await ReadHealthReport(client, "/health");

        foreach (var check in body.Checks)
        {
            check.Name.Should().NotBeNullOrWhiteSpace();
            check.Status.Should().NotBeNullOrWhiteSpace();
            check.Duration.Should().NotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public async Task Overall_ResponseIncludesTotalDuration()
    {
        using var client = CreateClient();

        var body = await ReadHealthReport(client, "/health");

        body.TotalDuration.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Overall_UnhealthyCheckReflectedInJson()
    {
        using var client = CreateClient(postgres: HealthStatus.Unhealthy);

        var body = await ReadHealthReport(client, "/health");

        body.Status.Should().Be("Unhealthy");
        body.Checks.Single(c => c.Name == "postgresql").Status.Should().Be("Unhealthy");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static async Task<HealthReportDto> ReadHealthReport(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<HealthReportDto>(body, JsonOptions)
               ?? throw new InvalidOperationException($"Failed to deserialise health report from {path}");
    }

    // ── Local DTOs — mirror the shape written by HealthCheckResponseWriter ────

    private sealed record HealthReportDto(
        string                     Status,
        string                     TotalDuration,
        IReadOnlyList<HealthCheckDto> Checks);

    private sealed record HealthCheckDto(
        string  Name,
        string  Status,
        string  Duration,
        string? Description);
}
