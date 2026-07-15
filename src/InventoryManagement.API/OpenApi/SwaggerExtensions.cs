using InventoryManagement.API.Versioning;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using System.Reflection;

namespace InventoryManagement.API.OpenApi;

/// <summary>
/// Registers Swagger / OpenAPI services.
///
/// <para>
/// <see cref="ConfigureSwaggerOptions"/> is registered as
/// <see cref="IConfigureOptions{TOptions}"/> so it runs automatically as part of
/// the options pipeline — no explicit call to <c>options.SwaggerDoc(...)</c> is
/// required in this extension.  One Swagger document is created per API version
/// discovered by <c>IApiVersionDescriptionProvider</c>.
/// </para>
///
/// <para>
/// XML documentation comments are included so that controller action summaries,
/// parameter descriptions, and response remarks flow into the Swagger UI and the
/// generated OpenAPI JSON without any extra tooling.
/// </para>
/// </summary>
public static class SwaggerExtensions
{
    public static IServiceCollection AddSwagger(this IServiceCollection services)
    {
        // Required for Swagger to discover minimal-API endpoints and versioned
        // controller routes exposed through IApiDescriptionProvider.
        services.AddEndpointsApiExplorer();

        // ConfigureSwaggerOptions creates one SwaggerDoc per API version.
        // Registered as IConfigureOptions<SwaggerGenOptions> so the options
        // system invokes it automatically before SwaggerGen runs.
        services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();

        services.AddSwaggerGen(options =>
        {
            // Surface XML doc comments (summaries, params, remarks) in the UI.
            // The file is generated at build time via GenerateDocumentationFile=true.
            var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
            var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
            if (File.Exists(xmlPath))
                options.IncludeXmlComments(xmlPath);

            // ── JWT Bearer security ───────────────────────────────────────────
            // Adds the "Authorize" padlock button to Swagger UI so that a bearer
            // token obtained from POST /auth/login can be pasted in once and
            // automatically sent as "Authorization: Bearer <token>" on every
            // subsequent request.
            var securityScheme = new OpenApiSecurityScheme
            {
                Name         = "Authorization",
                Description  = "Paste your JWT access token (without the 'Bearer ' prefix). Obtained from **POST /auth/login**.",
                In           = ParameterLocation.Header,
                Type         = SecuritySchemeType.Http,
                Scheme       = "bearer",
                BearerFormat = "JWT",
                Reference    = new OpenApiReference
                {
                    Id   = "Bearer",
                    Type = ReferenceType.SecurityScheme,
                },
            };

            options.AddSecurityDefinition("Bearer", securityScheme);

            // Apply the scheme globally so every endpoint shows the lock icon
            // and sends the token automatically once the user has authorised.
            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                { securityScheme, Array.Empty<string>() },
            });
        });

        return services;
    }
}
