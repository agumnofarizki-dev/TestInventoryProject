using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Persistence.Contexts;
using InventoryManagement.Persistence.Interceptors;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryManagement.Persistence.Extensions;

/// <summary>
/// Registers all Persistence-layer services into the DI container.
/// Called once from the API project's <c>Program.cs</c>:
/// <code>
///   builder.Services.AddPersistence(builder.Configuration);
/// </code>
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Register SlowQueryInterceptor as a singleton so it can be injected
        // into the DbContext. Infrastructure registers it as IInterceptor so
        // the DbContext can resolve all interceptors generically.
        services.AddSingleton<SlowQueryInterceptor>();
        services.AddSingleton<IInterceptor>(sp =>
            sp.GetRequiredService<SlowQueryInterceptor>());

        // ── EF Core DbContext ──────────────────────────────────────────────────────
        // Scoped lifetime matches the HTTP request scope — one context per request
        // ensures that all writes within a single command execute in the same
        // transaction / Unit of Work.
        //
        // The (IServiceProvider sp, DbContextOptionsBuilder options) overload is
        // used so that all IInterceptor singletons registered in DI are attached
        // without the DbContext knowing about each concrete type.
        services.AddDbContext<ApplicationDbContext>((sp, options) =>
        {
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsql =>
                {
                    npgsql.MigrationsAssembly(
                        typeof(ApplicationDbContext).Assembly.FullName);
                    // Automatically retry transient failures (tunnel drops, connection
                    // timeouts, etc.) up to 6 times with exponential back-off.
                    npgsql.EnableRetryOnFailure(
                        maxRetryCount:       6,
                        maxRetryDelay:       TimeSpan.FromSeconds(10),
                        errorCodesToAdd:     null);
                });

            // Attach all IInterceptor singletons registered in the DI container
            // (currently: SlowQueryInterceptor; future: audit, soft-delete, etc.).
            var interceptors = sp.GetServices<IInterceptor>();
            options.AddInterceptors(interceptors);
        });

        // ── IApplicationDbContext ─────────────────────────────────────────────
        // Application-layer handlers depend on the interface, not the concrete
        // context, so that they are testable without a real database.
        services.AddScoped<IApplicationDbContext>(
            sp => sp.GetRequiredService<ApplicationDbContext>());

        // ── ASP.NET Core Identity ─────────────────────────────────────────────
        // Registers UserManager, RoleManager, SignInManager and the related
        // services backed by the ApplicationDbContext (IdentityDbContext).
        // Configuration lives here because Persistence owns the DbContext and
        // the Identity EF Core store — Infrastructure merely consumes the services.
        services
            .AddIdentity<ApplicationUser, ApplicationRole>(options =>
            {
                // Password policy — tuned for security without excessive friction.
                options.Password.RequiredLength         = 8;
                options.Password.RequireDigit           = true;
                options.Password.RequireLowercase       = true;
                options.Password.RequireUppercase       = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequiredUniqueChars    = 1;

                // Lock out after 5 failed attempts for 15 minutes.
                options.Lockout.DefaultLockoutTimeSpan  = TimeSpan.FromMinutes(15);
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.AllowedForNewUsers      = true;

                // Unique email required — used as the primary identity identifier.
                options.User.RequireUniqueEmail = true;
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        return services;
    }
}
