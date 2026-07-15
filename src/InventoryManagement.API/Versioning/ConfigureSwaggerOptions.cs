using Asp.Versioning.ApiExplorer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace InventoryManagement.API.Versioning;

/// <summary>
/// Generates one Swagger document per discovered API version.
///
/// Registered as <c>IConfigureOptions&lt;SwaggerGenOptions&gt;</c> so it runs
/// automatically when <c>AddSwaggerGen</c> is configured — no manual version list
/// is maintained here. New API versions are picked up automatically.
/// </summary>
public sealed class ConfigureSwaggerOptions : IConfigureOptions<SwaggerGenOptions>
{
    private readonly IApiVersionDescriptionProvider _provider;

    public ConfigureSwaggerOptions(IApiVersionDescriptionProvider provider)
        => _provider = provider;

    /// <summary>
    /// Called by the DI system when <see cref="SwaggerGenOptions"/> is configured.
    /// Adds one <see cref="OpenApiInfo"/> entry per discovered API version.
    /// </summary>
    public void Configure(SwaggerGenOptions options)
    {
        foreach (var description in _provider.ApiVersionDescriptions)
            options.SwaggerDoc(description.GroupName, CreateInfo(description));
    }

    private static OpenApiInfo CreateInfo(ApiVersionDescription description)
    {
        var info = new OpenApiInfo
        {
            Title       = "Inventory Management API",
            Version     = description.ApiVersion.ToString(),
            Description = BuildDescription(description)
        };

        return info;
    }

    private static string BuildDescription(ApiVersionDescription description)
    {
        const string baseDescription =
            "Production-quality REST API for managing inventory, products, categories, and suppliers. " +
            "Follows RFC 7807 Problem Details for all error responses.";

        return description.IsDeprecated
            ? $"{baseDescription} **This API version is deprecated.**"
            : baseDescription;
    }
}
