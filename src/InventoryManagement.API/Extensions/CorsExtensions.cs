namespace InventoryManagement.API.Extensions;

/// <summary>
/// Registers and configures environment-aware CORS policies.
///
/// <para>
/// Two CORS concerns are addressed:
/// <list type="number">
///   <item>
///     <strong>Development</strong> — liberal policy allows all origins listed
///     in <c>Cors:AllowedOrigins</c> (typically the SPA dev-server origins
///     such as <c>http://localhost:3000</c> and <c>https://localhost:5173</c>).
///   </item>
///   <item>
///     <strong>Production</strong> — strict policy allows ONLY the origins
///     explicitly declared in configuration.  <c>AllowAnyOrigin()</c> is
///     never called in production; if no origins are configured the API
///     rejects all cross-origin requests (no <c>Access-Control-Allow-Origin</c>
///     header is emitted), which is the safe default.
///   </item>
/// </list>
/// </para>
///
/// <para>
/// <strong>AllowedOrigins</strong> must be set via configuration (or
/// environment variable override) before the service is deployed to
/// production.  See the <c>SECURITY.md</c> file for guidance.
/// </para>
///
/// <para>
/// <strong>Why no <c>AllowCredentials()</c> by default?</strong>
/// The API uses JWT Bearer tokens in the <c>Authorization</c> header, not
/// cookies.  Browser clients read the token from storage and attach it to
/// requests; no <c>Access-Control-Allow-Credentials: true</c> header is
/// needed for this pattern.  If cookie-based auth is added later, set
/// <c>Cors:AllowCredentials: true</c> AND ensure no wildcard origins are
/// used (the CORS spec forbids combining the two).
/// </para>
/// </summary>
public static class CorsExtensions
{
    /// <summary>The name of the CORS policy applied globally via <c>UseCors</c>.</summary>
    public const string PolicyName = "ApiCorsPolicy";

    /// <summary>
    /// Registers the CORS policy based on the current hosting environment.
    /// </summary>
    public static IServiceCollection AddCorsExtension(
        this IServiceCollection services,
        IConfiguration          configuration,
        IHostEnvironment        environment)
    {
        var settings = configuration
            .GetSection(CorsSettings.SectionName)
            .Get<CorsSettings>() ?? new CorsSettings();

        services.AddCors(options =>
        {
            options.AddPolicy(PolicyName, policy =>
            {
                var origins = settings.AllowedOrigins;

                if (origins is { Length: > 0 })
                {
                    policy.WithOrigins(origins);
                }
                else if (environment.IsDevelopment())
                {
                    // Fallback for local development when config is absent:
                    // allow the common SPA development server ports.
                    policy.WithOrigins(
                        "http://localhost:3000",
                        "https://localhost:3000",
                        "http://localhost:5173",
                        "https://localhost:5173",
                        "http://localhost:4200",
                        "https://localhost:4200");
                }
                else
                {
                    // Production with no origins configured: deny all cross-origin
                    // requests by not adding any Allow-Origin header.
                    // This is the safe default — do not call AllowAnyOrigin().
                    policy.WithOrigins(Array.Empty<string>());
                }

                policy
                    // Standard REST methods; OPTIONS is required for preflight.
                    .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
                    // Allow Authorization header (Bearer tokens) and our custom
                    // Correlation-ID header; clients can always read back the
                    // Correlation-ID they sent or the one we assigned.
                    .WithHeaders("Content-Type", "Authorization", "X-Correlation-ID", "Accept")
                    // Expose the server-assigned Correlation-ID so JS clients
                    // can log it alongside their own request records.
                    .WithExposedHeaders("X-Correlation-ID");

                if (settings.AllowCredentials)
                {
                    // Only enable if cookie auth is in use AND no wildcard origins
                    // are configured (enforced above by WithOrigins()).
                    policy.AllowCredentials();
                }
                else
                {
                    policy.DisallowCredentials();
                }
            });
        });

        return services;
    }
}

/// <summary>
/// Strongly-typed CORS settings, bound from the <c>"Cors"</c> configuration section.
/// </summary>
public sealed class CorsSettings
{
    public const string SectionName = "Cors";

    /// <summary>
    /// Explicit list of allowed origins.  Must be set in production via
    /// environment variable <c>Cors__AllowedOrigins__0</c>,
    /// <c>Cors__AllowedOrigins__1</c>, … or an equivalent secrets provider.
    /// </summary>
    public string[] AllowedOrigins { get; init; } = [];

    /// <summary>
    /// Set to <c>true</c> only when cookie-based authentication is in use.
    /// Defaults to <c>false</c> (Bearer-token auth does not require credentials).
    /// </summary>
    public bool AllowCredentials { get; init; } = false;
}
