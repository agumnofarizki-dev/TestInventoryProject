using AutoMapper;
using FluentValidation;
using InventoryManagement.Application.Behaviors;
using InventoryManagement.Application.Mappings;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryManagement.Application;

/// <summary>
/// Extension methods that register all Application-layer services into the
/// DI container. Called once from the API project's <c>Program.cs</c>:
/// <code>
///   builder.Services.AddApplication();
/// </code>
///
/// ──────────────────────────────────────────────────────────────────────
/// What this registers
/// ──────────────────────────────────────────────────────────────────────
///
/// MediatR
///   Scans this assembly for all IRequestHandler, INotificationHandler,
///   and IPipelineBehavior implementations and registers them.
///   Pipeline order: UnhandledExceptionBehavior → TelemetryBehavior
///   → MetricsBehavior → LoggingBehavior → PerformanceBehavior
///   → AuthorizationBehavior → ValidationBehavior → CachingBehavior → Handler.
///
/// AutoMapper
///   Registers <see cref="MappingProfile"/>, which auto-discovers every
///   DTO implementing IMapFrom&lt;T&gt; in this assembly.
///
/// FluentValidation
///   Scans this assembly for all AbstractValidator&lt;T&gt; subclasses and
///   registers each as IValidator&lt;T&gt;. The ValidationBehavior in the
///   MediatR pipeline resolves them at runtime.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        // ── MediatR ───────────────────────────────────────────────────────────
        // Registers handlers, notification handlers, and pipeline behaviours.
        // Behaviors execute in registration order (first registered = outermost).
        //
        // Full pipeline:
        //   UnhandledExceptionBehavior  — catches unexpected exceptions; logs at Error
        //   TelemetryBehavior           — OTel span for every command/query; wraps full inner pipeline
        //   MetricsBehavior             — OTel duration histogram for every command/query
        //   LoggingBehavior             — structured entry/exit log for every request
        //   PerformanceBehavior         — warns at >500 ms; measures inner pipeline only
        //   AuthorizationBehavior       — rejects unauthenticated requests (opt-in via IAuthorizedRequest)
        //   ValidationBehavior          — runs FluentValidation; throws ValidationException on failure
        //   CachingBehavior             — Redis cache for ICacheableQuery<T>; commands pass through
        //   → Handler
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);

            cfg.AddOpenBehavior(typeof(UnhandledExceptionBehavior<,>));
            cfg.AddOpenBehavior(typeof(TelemetryBehavior<,>));
            cfg.AddOpenBehavior(typeof(MetricsBehavior<,>));
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(PerformanceBehavior<,>));
            cfg.AddOpenBehavior(typeof(AuthorizationBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cfg.AddOpenBehavior(typeof(CachingBehavior<,>));
        });

        // ── AutoMapper ────────────────────────────────────────────────────────
        // Scan this assembly for every non-abstract Profile subclass and register
        // them all.  This picks up MappingProfile (IMapFrom<T> auto-discovery),
        // feature-specific profiles such as ProductProfile, and command-level
        // profiles such as CreateProductMappingProfile — no manual additions
        // needed when new profiles are introduced.
        //
        // Note: AutoMapper 16.x removed the AddAutoMapper(Assembly) overload;
        // this loop replicates that behaviour using AddProfile(Type).
        services.AddAutoMapper(cfg =>
        {
            var profiles = assembly
                .GetExportedTypes()
                .Where(t => t.IsClass && !t.IsAbstract && typeof(Profile).IsAssignableFrom(t));

            foreach (var profileType in profiles)
                cfg.AddProfile(profileType);
        });

        // ── FluentValidation ──────────────────────────────────────────────────
        // Auto-registers every AbstractValidator<T> in this assembly as
        // IValidator<T>. The ValidationBehavior resolves them via DI.
        services.AddValidatorsFromAssembly(assembly);

        // ── AutoMapper Type Converters ─────────────────────────────────────────
        // ITypeConverter<,> implementations that use constructor-injected services
        // (e.g. ICurrentUser, IDateTime) must be registered in the DI container so
        // that AutoMapper's service locator can resolve them.  A bare
        // Activator.CreateInstance call would fail for parameterised constructors.
        // We scan the assembly once and register every concrete converter as Transient.
        var typeConverterOpenInterface = typeof(AutoMapper.ITypeConverter<,>);
        var typeConverterTypes = assembly
            .GetExportedTypes()
            .Where(t => t.IsClass && !t.IsAbstract
                     && t.GetInterfaces().Any(i =>
                            i.IsGenericType
                         && i.GetGenericTypeDefinition() == typeConverterOpenInterface));
        foreach (var converterType in typeConverterTypes)
            services.AddTransient(converterType);

        // ── Options ───────────────────────────────────────────────────────────
        // Register PerformanceBehaviorOptions with defaults so the behavior
        // works out-of-the-box without any configuration in the host.
        // The API project can override the threshold by calling:
        //   services.Configure<PerformanceBehaviorOptions>(
        //       configuration.GetSection("Application:Performance"));
        services.AddOptions<PerformanceBehaviorOptions>();

        return services;
    }
}
