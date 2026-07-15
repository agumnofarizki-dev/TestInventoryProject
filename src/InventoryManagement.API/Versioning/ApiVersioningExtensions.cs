using Asp.Versioning;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryManagement.API.Versioning;

/// <summary>
/// Registers API versioning services.
///
/// Strategy: URL-segment versioning (<c>/api/v{N}/...</c>).
/// This is the most explicit and cache-friendly strategy — the version is visible
/// in the URL, works with reverse proxies, and does not rely on headers or
/// query strings that some HTTP clients strip.
/// </summary>
public static class ApiVersioningExtensions
{
    public static IServiceCollection AddApiVersioningExtension(
        this IServiceCollection services)
    {
        services
            .AddApiVersioning(options =>
            {
                // Default to v1.0 so clients that omit the version segment
                // still get a well-defined response.
                options.DefaultApiVersion                = new ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = true;

                // Adds api-supported-versions and api-deprecated-versions response
                // headers so clients can discover supported versions at runtime.
                options.ReportApiVersions = true;
            })
            .AddApiExplorer(options =>
            {
                // "'v'VVV" formats as "v1", "v1.1", "v2", etc.
                // Used as the Swagger document group name.
                options.GroupNameFormat = "'v'VVV";

                // Replaces {version:apiVersion} in route templates so Swagger
                // shows concrete paths like /api/v1/products, not the template.
                options.SubstituteApiVersionInUrl = true;
            });

        return services;
    }
}
