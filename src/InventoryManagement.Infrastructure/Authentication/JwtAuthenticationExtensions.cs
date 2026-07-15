using System.Text;
using InventoryManagement.Application.Common.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace InventoryManagement.Infrastructure.Authentication;

/// <summary>
/// Extension methods for registering JWT Bearer authentication into the DI
/// container and configuring token validation parameters.
///
/// <para>
/// Called from <see cref="DependencyInjection.AddInfrastructure"/> so that
/// <c>Program.cs</c> stays minimal. Call <c>app.UseAuthentication()</c> before
/// <c>app.UseAuthorization()</c> in the middleware pipeline.
/// </para>
/// </summary>
public static class JwtAuthenticationExtensions
{
    /// <summary>
    /// Registers <see cref="JwtTokenService"/> as <see cref="ITokenService"/>
    /// and configures the JWT Bearer authentication scheme with token validation
    /// parameters read from <see cref="JwtOptions"/>.
    /// </summary>
    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Bind and validate JwtOptions from configuration.
        services.Configure<JwtOptions>(
            configuration.GetSection(JwtOptions.SectionName));

        // Register the token service as Singleton — stateless, thread-safe.
        services.AddSingleton<ITokenService, JwtTokenService>();

        // Read options directly for validation parameter setup.
        // IOptions<JwtOptions> is not yet available at this point (DI not built),
        // so bind the section into a local instance.
        var jwtSection = configuration.GetSection(JwtOptions.SectionName);
        var secret     = jwtSection["Secret"] ?? string.Empty;
        var issuer     = jwtSection["Issuer"]   ?? "InventoryManagement";
        var audience   = jwtSection["Audience"] ?? "InventoryManagement";

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));

        services
            .AddAuthentication()
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    // Signature
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey         = key,

                    // Claims
                    ValidateIssuer   = true,
                    ValidIssuer      = issuer,
                    ValidateAudience = true,
                    ValidAudience    = audience,

                    // Time
                    ValidateLifetime       = true,
                    ClockSkew              = TimeSpan.FromSeconds(30),
                    RequireExpirationTime  = true,

                    // Map standard JWT claim names to .NET ClaimTypes so that
                    // ClaimTypes.NameIdentifier reads "sub" and ClaimTypes.Role reads "role".
                    NameClaimType = System.Security.Claims.ClaimTypes.Name,
                    RoleClaimType = System.Security.Claims.ClaimTypes.Role,
                };

                // Suppress ASP.NET Core's automatic claim type remapping —
                // the middleware would otherwise rename "sub" to the long-form
                // ClaimTypes.NameIdentifier URI, breaking CurrentUserService reads.
                options.MapInboundClaims = false;

                // Return 401 with a minimal JSON body instead of redirecting to
                // a login page (default cookie-auth behaviour).
                options.Events = new JwtBearerEvents
                {
                    OnChallenge = ctx =>
                    {
                        ctx.HandleResponse();
                        ctx.Response.StatusCode  = 401;
                        ctx.Response.ContentType = "application/problem+json";
                        return ctx.Response.WriteAsync(
                            """{"type":"https://tools.ietf.org/html/rfc7235#section-3.1","title":"Unauthorized","status":401}""");
                    },
                    OnForbidden = ctx =>
                    {
                        ctx.Response.StatusCode  = 403;
                        ctx.Response.ContentType = "application/problem+json";
                        return ctx.Response.WriteAsync(
                            """{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Forbidden","status":403}""");
                    },
                };
            });

        // PostConfigure runs after ALL Configure/IConfigureOptions registrations,
        // including AddIdentity<>'s internal AddAuthentication() call which resets
        // the default scheme to cookie auth.  This ensures JWT Bearer is always
        // the default scheme regardless of service registration order.
        services.PostConfigure<AuthenticationOptions>(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme    = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultScheme             = JwtBearerDefaults.AuthenticationScheme;
        });

        return services;
    }
}
