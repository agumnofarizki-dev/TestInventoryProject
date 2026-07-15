using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryManagement.Infrastructure.BackgroundJobs;

/// <summary>
/// Extension methods that register all background-job infrastructure in the
/// dependency-injection container.
///
/// <para>
/// Call from
/// <c>InventoryManagement.Infrastructure.DependencyInjection.AddInfrastructure</c>:
/// <code>
/// services.AddBackgroundJobs(configuration);
/// </code>
/// </para>
///
/// <para>
/// <strong>Registrations:</strong>
/// <list type="number">
///   <item>
///     <see cref="BackgroundJobSettings"/> bound from the
///     <c>"BackgroundJobs"</c> configuration section via the Options pattern.
///   </item>
///   <item>
///     <see cref="BackgroundJobStatusTracker"/> — singleton; shared between
///     the hosted services (writers) and <see cref="BackgroundJobsHealthCheck"/>
///     (reader).
///   </item>
///   <item>
///     <see cref="CacheCleanupBackgroundService"/> and
///     <see cref="LowStockMonitoringBackgroundService"/> — registered as
///     <c>IHostedService</c> implementations via
///     <see cref="ServiceCollectionHostedServiceExtensions.AddHostedService{TImplementation}"/>.
///   </item>
///   <item>
///     <see cref="BackgroundJobsHealthCheck"/> — registered as a transient
///     <c>IHealthCheck</c>; the health-check registration itself lives in
///     <c>HealthCheckExtensions</c> in the API project so that all health
///     checks are configured in one place.
///   </item>
/// </list>
/// </para>
/// </summary>
public static class BackgroundJobExtensions
{
    /// <summary>
    /// Registers all background-job services.
    /// </summary>
    public static IServiceCollection AddBackgroundJobs(
        this IServiceCollection services,
        IConfiguration          configuration)
    {
        // Options Pattern: bind BackgroundJobSettings from configuration.
        services.Configure<BackgroundJobSettings>(
            configuration.GetSection(BackgroundJobSettings.SectionName));

        // Singleton status tracker shared by all hosted services and the health check.
        services.AddSingleton<BackgroundJobStatusTracker>();

        // Health check — registered as transient so the DI container resolves
        // a fresh instance per health-check evaluation.
        services.AddTransient<BackgroundJobsHealthCheck>();

        // Hosted services — the host manages their lifetime as singletons.
        services.AddHostedService<CacheCleanupBackgroundService>();
        services.AddHostedService<LowStockMonitoringBackgroundService>();

        return services;
    }
}
