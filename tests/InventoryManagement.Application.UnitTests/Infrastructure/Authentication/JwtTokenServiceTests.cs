using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using InventoryManagement.Application.Common.Authentication;
using InventoryManagement.Infrastructure.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace InventoryManagement.Application.UnitTests.Infrastructure.Authentication;

/// <summary>
/// Unit tests for <see cref="JwtTokenService"/>.
///
/// <para>
/// All tests interact with the service through the <see cref="ITokenService"/>
/// interface — no JWT-specific types appear in the assertions.  The concrete
/// <c>JwtTokenService</c> type is used only to construct the instance under
/// test; it is never down-cast or reflected upon.
/// </para>
/// </summary>
public sealed class JwtTokenServiceTests
{
    private const string ValidSecret = "test-secret-key-that-is-at-least-32-chars-long";
    private const string Issuer      = "TestIssuer";
    private const string Audience    = "TestAudience";

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static JwtTokenService CreateService(
        int     expiryMinutes     = 60,
        int     refreshExpiryDays = 7,
        string? secret            = null)
    {
        var opts = Options.Create(new JwtOptions
        {
            Secret                 = secret ?? ValidSecret,
            Issuer                 = Issuer,
            Audience               = Audience,
            ExpiryMinutes          = expiryMinutes,
            RefreshTokenExpiryDays = refreshExpiryDays,
        });
        return new JwtTokenService(opts);
    }

    /// <summary>Creates an application-layer user POCO. No Identity types involved.</summary>
    private static AuthenticatedUser CreateAuthUser(
        string? email = null,
        IReadOnlyList<string>? roles = null)
        => new(
            UserId:   Guid.NewGuid(),
            UserName: "jane.doe",
            Email:    email ?? "jane@example.com",
            FullName: "Jane Doe",
            Roles:    roles ?? Array.Empty<string>());

    private static TokenValidationParameters BuildValidationParams() =>
        new()
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey         = new SymmetricSecurityKey(
                System.Text.Encoding.UTF8.GetBytes(ValidSecret)),
            ValidateIssuer           = true,
            ValidIssuer              = Issuer,
            ValidateAudience         = true,
            ValidAudience            = Audience,
            ValidateLifetime         = false,
            NameClaimType            = "name",
            RoleClaimType            = "role",
        };

    /// <summary>
    /// Full token validation using the Wilson 8 <see cref="JsonWebTokenHandler"/>,
    /// which matches the runtime version loaded by ASP.NET Core 8.
    /// </summary>
    private static ClaimsPrincipal ValidateToken(string tokenString)
    {
        var handler = new JsonWebTokenHandler();
        var result  = handler.ValidateTokenAsync(tokenString, BuildValidationParams())
                             .GetAwaiter().GetResult();
        if (!result.IsValid)
            throw result.Exception ?? new Exception("Token validation failed.");
        return new ClaimsPrincipal(result.ClaimsIdentity);
    }

    /// <summary>Parses the raw JWT without validation for direct claim inspection.</summary>
    private static JsonWebToken ReadToken(string tokenString) => new(tokenString);

    // ── AuthenticateAsync — AuthenticationResult metadata ────────────────────

    [Fact]
    public async Task AuthenticateAsync_Returns_BearerType()
    {
        var result = await CreateService().AuthenticateAsync(CreateAuthUser());

        result.TokenType.Should().Be("Bearer");
    }

    [Fact]
    public async Task AuthenticateAsync_AccessToken_IsValidJwt()
    {
        var result = await CreateService().AuthenticateAsync(CreateAuthUser());

        new JwtSecurityTokenHandler().CanReadToken(result.AccessToken).Should().BeTrue();
    }

    [Fact]
    public async Task AuthenticateAsync_ExpiresAt_MatchesConfiguredLifetime()
    {
        var before = DateTime.UtcNow;
        var result = await CreateService(expiryMinutes: 30).AuthenticateAsync(CreateAuthUser());
        var after  = DateTime.UtcNow;

        result.ExpiresAt.Should().BeOnOrAfter(before.AddMinutes(30));
        result.ExpiresAt.Should().BeOnOrBefore(after.AddMinutes(30).AddSeconds(5));
    }

    [Fact]
    public async Task AuthenticateAsync_RefreshTokenExpiresAt_MatchesConfiguredLifetime()
    {
        var before = DateTime.UtcNow;
        var result = await CreateService(refreshExpiryDays: 7).AuthenticateAsync(CreateAuthUser());
        var after  = DateTime.UtcNow;

        result.RefreshTokenExpiresAt.Should().BeOnOrAfter(before.AddDays(7));
        result.RefreshTokenExpiresAt.Should().BeOnOrBefore(after.AddDays(7).AddSeconds(5));
    }

    [Fact]
    public async Task AuthenticateAsync_User_IsPreservedInResult()
    {
        var authUser = CreateAuthUser("test@corp.com");
        var result   = await CreateService().AuthenticateAsync(authUser);

        result.User.Should().BeSameAs(authUser);
    }

    // ── AuthenticateAsync — access-token claims ───────────────────────────────

    [Fact]
    public async Task AuthenticateAsync_AccessToken_ContainsSubClaim()
    {
        var authUser = CreateAuthUser();
        var result   = await CreateService().AuthenticateAsync(authUser);

        // sub is a registered JWT claim — readable from JwtSecurityToken.Subject.
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.AccessToken);
        jwt.Subject.Should().Be(authUser.UserId.ToString());
    }

    [Fact]
    public async Task AuthenticateAsync_AccessToken_ContainsEmailClaim()
    {
        var authUser = CreateAuthUser("test@acme.com");
        var result   = await CreateService().AuthenticateAsync(authUser);

        // JwtSecurityToken constructor does not apply the outbound claim-type map,
        // so ClaimTypes.Email (full URI) is the key in the payload.
        var email = ReadToken(result.AccessToken).GetClaim(ClaimTypes.Email).Value;
        email.Should().Be("test@acme.com");
    }

    [Fact]
    public async Task AuthenticateAsync_AccessToken_ContainsRoleClaims()
    {
        var roles    = new[] { "Admin", "Manager" };
        var authUser = CreateAuthUser(roles: roles);
        var result   = await CreateService().AuthenticateAsync(authUser);

        var tokenRoles = ReadToken(result.AccessToken).Claims
            .Where(c => c.Type == ClaimTypes.Role)
            .Select(c => c.Value)
            .ToList();

        tokenRoles.Should().BeEquivalentTo(roles);
    }

    [Fact]
    public async Task AuthenticateAsync_AccessToken_HasConfiguredIssuerAndAudience()
    {
        var result = await CreateService().AuthenticateAsync(CreateAuthUser());

        // Full validation enforces issuer + audience; throws on mismatch.
        var act = () => ValidateToken(result.AccessToken);
        act.Should().NotThrow();

        ReadToken(result.AccessToken).Issuer.Should().Be(Issuer);
    }

    [Fact]
    public async Task AuthenticateAsync_EachCall_ProducesUniqueJti()
    {
        var svc      = CreateService();
        var authUser = CreateAuthUser();

        var r1 = await svc.AuthenticateAsync(authUser);
        var r2 = await svc.AuthenticateAsync(authUser);

        var jti1 = ReadToken(r1.AccessToken).Id;
        var jti2 = ReadToken(r2.AccessToken).Id;

        jti1.Should().NotBeNullOrEmpty();
        jti2.Should().NotBeNullOrEmpty();
        jti1.Should().NotBe(jti2);
    }

    // ── AuthenticateAsync — refresh token ─────────────────────────────────────

    [Fact]
    public async Task AuthenticateAsync_RefreshToken_IsNonEmpty()
    {
        var result = await CreateService().AuthenticateAsync(CreateAuthUser());
        result.RefreshToken.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task AuthenticateAsync_RefreshToken_IsBase64With64Bytes()
    {
        var result  = await CreateService().AuthenticateAsync(CreateAuthUser());
        var decoded = Convert.FromBase64String(result.RefreshToken);
        decoded.Length.Should().Be(64, "64 bytes = 512 bits of entropy");
    }

    [Fact]
    public async Task AuthenticateAsync_EachCall_ProducesUniqueRefreshToken()
    {
        var svc      = CreateService();
        var authUser = CreateAuthUser();

        var r1 = await svc.AuthenticateAsync(authUser);
        var r2 = await svc.AuthenticateAsync(authUser);

        r1.RefreshToken.Should().NotBe(r2.RefreshToken);
    }

    // ── ValidateRefreshTokenAsync ─────────────────────────────────────────────

    [Fact]
    public async Task ValidateRefreshTokenAsync_ValidToken_ReturnsIsValid()
    {
        var svc         = CreateService();
        var freshResult = await svc.AuthenticateAsync(CreateAuthUser());
        var validation  = await svc.ValidateRefreshTokenAsync(freshResult.RefreshToken);

        validation.IsValid.Should().BeTrue();
        validation.Reason.Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task ValidateRefreshTokenAsync_EmptyOrNull_ReturnsInvalid(string? token)
    {
        var validation = await CreateService().ValidateRefreshTokenAsync(token!);

        validation.IsValid.Should().BeFalse();
        validation.Reason.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task ValidateRefreshTokenAsync_NotBase64_ReturnsInvalid()
    {
        var validation = await CreateService().ValidateRefreshTokenAsync("not-valid-base64-!!!!");

        validation.IsValid.Should().BeFalse();
        validation.Reason.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task ValidateRefreshTokenAsync_TooShort_ReturnsInvalid()
    {
        // 32 bytes (256 bits) — below the 512-bit minimum.
        var shortToken = Convert.ToBase64String(new byte[32]);
        var validation = await CreateService().ValidateRefreshTokenAsync(shortToken);

        validation.IsValid.Should().BeFalse();
        validation.Reason.Should().NotBeNullOrWhiteSpace();
    }
}
