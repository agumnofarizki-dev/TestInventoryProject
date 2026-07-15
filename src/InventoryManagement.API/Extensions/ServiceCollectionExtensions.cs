using InventoryManagement.API.Middlewares;
using InventoryManagement.API.OpenApi;
using InventoryManagement.API.Versioning;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace InventoryManagement.API.Extensions;

/// <summary>
/// Registers all API presentation-layer services into the DI container.
///
/// <para>
/// Called once from <c>Program.cs</c>:
/// <code>
///   builder.Services.AddPresentation(builder.Configuration, builder.Environment);
/// </code>
/// </para>
///
/// <para>
/// Keeps <c>Program.cs</c> minimal by grouping all presentation concerns under
/// a single well-named method. Each sub-registration is delegated to a focused
/// extension method in its own file so individual concerns remain independently
/// readable and configurable.
/// </para>
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPresentation(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services
            .AddControllers()
            .AddJsonOptions(options =>
            {
                // camelCase property names — aligns with React / TypeScript conventions.
                options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;

                // Omit null properties from responses to keep payloads lean.
                options.JsonSerializerOptions.DefaultIgnoreCondition =
                    JsonIgnoreCondition.WhenWritingNull;

                // Serialize enums as strings (e.g. "Active") instead of ints.
                options.JsonSerializerOptions.Converters.Add(
                    new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
            });

        // RFC 7807 ProblemDetails for all 4xx/5xx responses, including
        // model-binding errors automatically handled by [ApiController].
        // CustomizeProblemDetails adds the traceId to every response so that
        // clients can quote it when reporting errors and engineers can correlate
        // it with structured logs.
        //
        // Security hardening:
        //   - The "exceptionDetails" extension (added by ASP.NET Core in
        //     Development mode) is stripped unconditionally so that stack traces
        //     never reach clients regardless of deployment environment.
        //   - Internal exception type names are suppressed on 500 responses via
        //     ExceptionHandlingMiddleware.ResolveDetail().
        services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = ctx =>
            {
                // Provide the correlation handle so clients can reference it.
                ctx.ProblemDetails.Extensions["traceId"] =
                    ctx.HttpContext.TraceIdentifier;

                // RFC 7807 §3.3: "instance" identifies the specific occurrence.
                // Use the request path so logs can be matched without guessing.
                ctx.ProblemDetails.Instance ??=
                    ctx.HttpContext.Request.Path;

                // Strip ASP.NET Core's developer-mode exception details that
                // can leak stack traces, file paths, or connection strings.
                ctx.ProblemDetails.Extensions.Remove("exceptionDetails");
                ctx.ProblemDetails.Extensions.Remove("exception");
            };
        });

        // ExceptionHandlingMiddleware maps all known Application- and Domain-layer
        // exceptions to RFC 7807 ProblemDetails. Invoked by app.UseExceptionHandler()
        // in ApplicationBuilderExtensions.UsePresentation().
        services.AddExceptionHandler<ExceptionHandlingMiddleware>();

        services.AddApiVersioningExtension();
        services.AddSwagger();
        services.AddCorsExtension(configuration, environment);
        services.AddHealthChecksExtension(configuration);
        services.AddRateLimitingExtension(configuration);
        services.AddHsts(options =>
        {
            // 1-year max-age; IncludeSubDomains so subdomains are also upgraded.
            // Preload requires an additional opt-in submission to the browser
            // preload list — omit until the domain is confirmed stable.
            // UseHsts() is called only in Production (see ApplicationBuilderExtensions).
            options.MaxAge           = TimeSpan.FromDays(365);
            options.IncludeSubDomains = true;
            options.Preload          = false;
        });

        return services;
    }
}
