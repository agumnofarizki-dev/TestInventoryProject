using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Infrastructure.Authentication;
using InventoryManagement.Infrastructure.BackgroundJobs;
using InventoryManagement.Infrastructure.Caching;
using InventoryManagement.Infrastructure.Clock;
using InventoryManagement.Infrastructure.CurrentUser;
using InventoryManagement.Infrastructure.Extensions;
using InventoryManagement.Infrastructure.Identity;
using InventoryManagement.Infrastructure.Observability;
using InventoryManagement.Infrastructure.Seeding;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace InventoryManagement.Infrastructure;

/// <summary>
/// Composition root for the Infrastructure layer.
///
/// <para>
/// Call <c>services.AddInfrastructure(configuration)</c> from the API's
/// <c>Program.cs</c> alongside <c>AddApplication()</c> and <c>AddPersistence()</c>.
/// </para>
///
/// <para>
/// Every registration below is a placeholder that throws
/// <see cref="NotImplementedException"/> when resolved at runtime. Replace each
/// lambda with a concrete implementation class as each service is built out.
/// That keeps the DI graph wired up and discoverable without requiring all
/// implementations to exist simultaneously.
/// </para>
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers all Infrastructure-layer services with the DI container.
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddCurrentUser();
        services.AddClockPlaceholder();
        services.AddIdentityServices();
        services.AddRedisCache(configuration);
        services.AddFileStoragePlaceholder();
        services.AddObservability(configuration);
        services.AddBackgroundJobs(configuration);
        services.AddJwtAuthentication(configuration);
        services.AddAuthorizationPolicies();
        services.AddDatabaseSeeding();

        return services;
    }

    // ── Identity ──────────────────────────────────────────────────────────────
    private static IServiceCollection AddIdentityServices(
        this IServiceCollection services)
    {
        services.AddScoped<IIdentityService, IdentityService>();
        return services;
    }

    // ── CurrentUser ───────────────────────────────────────────────────────────
    private static IServiceCollection AddCurrentUser(
        this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUserService>();

        return services;
    }

    // ── Clock ─────────────────────────────────────────────────────────────────
    private static IServiceCollection AddClockPlaceholder(
        this IServiceCollection services)
    {
        services.AddSingleton<IDateTime, SystemDateTimeService>();

        return services;
    }

    // ── Caching ───────────────────────────────────────────────────────────────
    // Registers StackExchange.Redis as the IDistributedCache provider and wires
    // RedisCacheService as the ICacheService implementation.
    // Configuration is read from the "Redis" section of appsettings.json.
    private static IServiceCollection AddRedisCache(
        this IServiceCollection services,
        IConfiguration          configuration)
    {
        // Bind and register RedisSettings so they are injectable via IOptions<RedisSettings>.
        services.Configure<RedisSettings>(
            configuration.GetSection(RedisSettings.SectionName));

        // Bind and register CacheOptions so CachingBehavior can resolve per-policy TTLs.
        services.Configure<CacheOptions>(
            configuration.GetSection(CacheOptions.SectionName));

        var section      = configuration.GetSection(RedisSettings.SectionName);
        var instanceName = section["InstanceName"] ?? "InventoryManagement:";

        // Register IConnectionMultiplexer as a shared singleton.
        //   - abortConnect=false: the application starts successfully even when
        //     Redis is temporarily unavailable; the multiplexer retries in the background.
        //   - ConnectRetry / ConnectTimeout / SyncTimeout / Ssl are read from
        //     IOptions<RedisSettings> resolved lazily at first use.
        services.AddSingleton<IConnectionMultiplexer>(sp =>
        {
            var settings = sp.GetRequiredService<IOptions<RedisSettings>>().Value;
            var config   = ConfigurationOptions.Parse(settings.ConnectionString);
            config.AbortOnConnectFail = false;
            config.ConnectRetry       = settings.ConnectRetry;
            config.ConnectTimeout     = settings.ConnectTimeout;
            config.SyncTimeout        = settings.SyncTimeout;
            config.Ssl                = settings.Ssl;
            return ConnectionMultiplexer.Connect(config);
        });

        // Register the Redis-backed IDistributedCache.
        // The instance name prefix is set here; the connection is wired via the
        // post-configure step below so both IDistributedCache and the directly-
        // injected IConnectionMultiplexer share a single TCP connection pool.
        services.AddStackExchangeRedisCache(options =>
        {
            options.InstanceName = instanceName;
        });

        // Share the singleton IConnectionMultiplexer with IDistributedCache by
        // setting ConnectionMultiplexerFactory via IPostConfigureOptions.
        // This avoids opening a second connection pool for the cache client.
        services.AddSingleton<IPostConfigureOptions<RedisCacheOptions>>(sp =>
            new SharedMultiplexerPostConfigure(
                sp.GetRequiredService<IConnectionMultiplexer>()));

        // Register ICacheService as scoped.
        services.AddScoped<ICacheService, RedisCacheService>();

        return services;
    }

    /// <summary>
    /// Wires the singleton <see cref="IConnectionMultiplexer"/> into
    /// <see cref="RedisCacheOptions"/> so <see cref="IDistributedCache"/> and
    /// <see cref="RedisCacheService"/> share the same multiplexer instance.
    /// </summary>
    private sealed class SharedMultiplexerPostConfigure
        : IPostConfigureOptions<RedisCacheOptions>
    {
        private readonly IConnectionMultiplexer _multiplexer;

        public SharedMultiplexerPostConfigure(IConnectionMultiplexer multiplexer)
            => _multiplexer = multiplexer;

        public void PostConfigure(string? name, RedisCacheOptions options)
            => options.ConnectionMultiplexerFactory =
                () => Task.FromResult(_multiplexer);
    }

    // ── Caching (placeholder — kept for reference, no longer registered) ──────
    // Remove this method when the placeholder is fully retired.
    private static IServiceCollection AddCachePlaceholder(
        this IServiceCollection services)
    {
        services.AddScoped<ICacheService>(
            _ => throw new NotImplementedException(
                "CacheService is not yet implemented. " +
                "Create Infrastructure/Caching/CacheService.cs " +
                "and update AddCachePlaceholder()."));

        return services;
    }

    // ── File / Image storage ──────────────────────────────────────────────────
    // Replace with: services.AddScoped<IImageStorage, ImageStorageService>();
    private static IServiceCollection AddFileStoragePlaceholder(
        this IServiceCollection services)
    {
        services.AddScoped<IImageStorage>(
            _ => throw new NotImplementedException(
                "ImageStorageService is not yet implemented. " +
                "Create Infrastructure/Files/ImageStorageService.cs " +
                "and update AddFileStoragePlaceholder()."));

        return services;
    }

    // ── Database seeding ──────────────────────────────────────────────────────
    // Seeders are Scoped so they share the same DbContext and Identity managers
    // within the seeding scope created in Program.cs.
    private static IServiceCollection AddDatabaseSeeding(
        this IServiceCollection services)
    {
        // Orchestrator
        services.AddScoped<IDatabaseSeeder, DatabaseSeeder>();

        // Individual seeders — executed in ascending ISeeder.Order.
        services.AddScoped<ISeeder, RoleSeeder>();
        services.AddScoped<ISeeder, UserSeeder>();
        services.AddScoped<ISeeder, CategorySeeder>();
        services.AddScoped<ISeeder, SupplierSeeder>();
        services.AddScoped<ISeeder, ProductSeeder>();
        services.AddScoped<ISeeder, InventorySeeder>();

        return services;
    }
}
