using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace InventoryManagement.API.IntegrationTests;

/// <summary>
/// <see cref="WebApplicationFactory{TEntryPoint}"/> for health-check integration tests.
///
/// <para>
/// Replaces all registered health checks with <see cref="StaticHealthCheck"/>
/// instances whose result is determined at construction time. This removes the
/// dependency on a real PostgreSQL or Redis instance, letting tests focus purely
/// on the HTTP endpoint behaviour (status codes, JSON shape, filtering by tag).
/// </para>
///
/// <para>
/// Usage:
/// <code>
/// using var factory = new HealthCheckWebApplicationFactory(
///     postgresStatus: HealthStatus.Unhealthy);
/// var response = await factory.CreateClient().GetAsync("/health/ready");
/// </code>
/// </para>
/// </summary>
public sealed class HealthCheckWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly HealthStatus _postgresStatus;
    private readonly HealthStatus _redisStatus;

    /// <param name="postgresStatus">
    /// Status returned by the <c>postgresql</c> health check.
    /// Defaults to <see cref="HealthStatus.Healthy"/>.
    /// </param>
    /// <param name="redisStatus">
    /// Status returned by the <c>redis</c> health check.
    /// Defaults to <see cref="HealthStatus.Healthy"/>.
    /// </param>
    public HealthCheckWebApplicationFactory(
        HealthStatus postgresStatus = HealthStatus.Healthy,
        HealthStatus redisStatus    = HealthStatus.Healthy)
    {
        _postgresStatus = postgresStatus;
        _redisStatus    = redisStatus;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // ConfigureTestServices runs after Program.cs, so this Configure<T>
        // call is applied last, allowing Clear() + re-add to fully own the
        // set of registered health checks.
        builder.ConfigureTestServices(services =>
            services.Configure<HealthCheckServiceOptions>(options =>
            {
                options.Registrations.Clear();

                options.Registrations.Add(new HealthCheckRegistration(
                    name:          "self",
                    instance:      new StaticHealthCheck(
                                       HealthCheckResult.Healthy("Application process is running.")),
                    failureStatus: HealthStatus.Unhealthy,
                    tags:          ["live"]));

                options.Registrations.Add(new HealthCheckRegistration(
                    name:          "postgresql",
                    instance:      new StaticHealthCheck(
                                       new HealthCheckResult(_postgresStatus, "PostgreSQL")),
                    failureStatus: HealthStatus.Unhealthy,
                    tags:          ["database", "postgresql", "ready"]));

                options.Registrations.Add(new HealthCheckRegistration(
                    name:          "redis",
                    instance:      new StaticHealthCheck(
                                       new HealthCheckResult(_redisStatus, "Redis")),
                    failureStatus: HealthStatus.Unhealthy,
                    tags:          ["cache", "redis", "ready"]));
            }));
    }
}

/// <summary>
/// <see cref="IHealthCheck"/> that always returns a pre-determined
/// <see cref="HealthCheckResult"/>. Stateless and allocation-free on the hot path.
/// </summary>
internal sealed class StaticHealthCheck : IHealthCheck
{
    private readonly HealthCheckResult _result;

    public StaticHealthCheck(HealthCheckResult result) => _result = result;

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken  cancellationToken = default)
        => Task.FromResult(_result);
}
