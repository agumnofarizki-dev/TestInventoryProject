using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using InventoryManagement.Application.Common.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using AppTokenValidationResult = InventoryManagement.Application.Common.Authentication.TokenValidationResult;

namespace InventoryManagement.Infrastructure.Authentication;

/// <summary>
/// JWT-based implementation of <see cref="ITokenService"/>.
///
/// <para>
/// <strong>Identity isolation:</strong> This class accepts <see cref="AuthenticatedUser"/>
/// — the application-layer POCO — never <c>ApplicationUser</c> or any ASP.NET Core
/// Identity type. All JWT implementation details (algorithm, claim names, signing
/// key, serialisation) are contained here and never leak into the Application layer.
/// </para>
///
/// <para>
/// <strong>Swappability:</strong> Replacing this class with a PASETO, opaque-token,
/// or OAuth 2.0 / OIDC implementation requires only a DI re-registration in
/// <see cref="JwtAuthenticationExtensions"/> — no handler or domain code changes.
/// </para>
///
/// <para>
/// <strong>Token structure (HS256 / compact JWT serialisation):</strong>
/// <list type="bullet">
///   <item><c>sub</c>        — user ID (UUID string)</item>
///   <item><c>jti</c>        — unique token ID (enables per-token revocation)</item>
///   <item><c>ClaimTypes.Name</c>         — username</item>
///   <item><c>ClaimTypes.Email</c>        — email address</item>
///   <item><c>ClaimTypes.NameIdentifier</c> — user ID (for ASP.NET Core compatibility)</item>
///   <item><c>given_name</c> — full display name</item>
///   <item><c>ClaimTypes.Role</c>         — one claim per assigned role</item>
///   <item><c>iss</c>, <c>aud</c>, <c>iat</c>, <c>nbf</c>, <c>exp</c> — standard claims</item>
/// </list>
/// </para>
///
/// <para>
/// Registered as <em>Singleton</em>: the token handler, symmetric key, and
/// signing credentials are allocated once and reused across all requests.
/// </para>
/// </summary>
public sealed class JwtTokenService : ITokenService
{
    private const string BearerTokenType = "Bearer";

    private readonly JwtOptions              _options;
    private readonly JwtSecurityTokenHandler _tokenHandler = new() { MapInboundClaims = false };
    private readonly SigningCredentials      _signingCredentials;

    public JwtTokenService(IOptions<JwtOptions> options)
    {
        _options = options.Value;

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Secret));
        _signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    /// <inheritdoc />
    public Task<AuthenticationResult> AuthenticateAsync(
        AuthenticatedUser user,
        CancellationToken cancellationToken = default)
    {
        var now              = DateTime.UtcNow;
        var accessExpiry     = now.AddMinutes(_options.ExpiryMinutes);
        var refreshExpiry    = now.AddDays(_options.RefreshTokenExpiryDays);

        var accessToken      = GenerateAccessToken(user, now, accessExpiry);
        var refreshToken     = GenerateRefreshToken();

        var result = new AuthenticationResult(
            AccessToken:           accessToken,
            RefreshToken:          refreshToken,
            TokenType:             BearerTokenType,
            ExpiresAt:             accessExpiry,
            RefreshTokenExpiresAt: refreshExpiry,
            User:                  user);

        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<AppTokenValidationResult> ValidateRefreshTokenAsync(
        string            refreshToken,
        CancellationToken cancellationToken = default)
    {
        // Structural validation only — not a substitute for database revocation checks.
        // A well-formed refresh token is a non-empty Base64 string with at least 64
        // decoded bytes (512 bits of entropy). Tokens shorter than this are rejected
        // as obviously malformed without touching the database.
        if (string.IsNullOrWhiteSpace(refreshToken))
            return Task.FromResult(new AppTokenValidationResult(false, Reason: "Token is null or empty."));

        try
        {
            var decoded = Convert.FromBase64String(refreshToken);
            return decoded.Length >= 64
                ? Task.FromResult(new AppTokenValidationResult(true))
                : Task.FromResult(new AppTokenValidationResult(false, Reason: "Token entropy is insufficient."));
        }
        catch (FormatException)
        {
            return Task.FromResult(new AppTokenValidationResult(false, Reason: "Token is not valid Base64."));
        }
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    private string GenerateAccessToken(AuthenticatedUser user, DateTime now, DateTime expiry)
    {
        var claims = BuildClaims(user, now);

        // Use the JwtSecurityToken constructor directly. This is the stable API
        // that correctly embeds issuer and audience even when the Wilson 7.x JWT
        // library runs alongside Wilson 8.x Microsoft.IdentityModel.Tokens at runtime.
        var jwt = new JwtSecurityToken(
            issuer:             _options.Issuer,
            audience:           _options.Audience,
            claims:             claims,
            notBefore:          now,
            expires:            expiry,
            signingCredentials: _signingCredentials);

        return _tokenHandler.WriteToken(jwt);
    }

    private static string GenerateRefreshToken()
    {
        // 64 random bytes = 512 bits of entropy — well above the 128-bit minimum
        // recommended by NIST SP 800-63B for high-assurance tokens.
        Span<byte> bytes = stackalloc byte[64];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes);
    }

    private static List<Claim> BuildClaims(AuthenticatedUser user, DateTime now)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub,       user.UserId.ToString()),
            new(JwtRegisteredClaimNames.Jti,       Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Iat,       new DateTimeOffset(now).ToUnixTimeSeconds().ToString(),
                                                    ClaimValueTypes.Integer64),
            new(ClaimTypes.NameIdentifier,         user.UserId.ToString()),
            new(ClaimTypes.Name,                   user.UserName),
            new(ClaimTypes.Email,                  user.Email),
            new(JwtRegisteredClaimNames.GivenName, user.FullName),
        };

        foreach (var role in user.Roles)
            claims.Add(new Claim(ClaimTypes.Role, role));

        return claims;
    }
}
