using System.Security.Claims;
using InventoryManagement.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace InventoryManagement.Infrastructure.Identity;

/// <summary>
/// Extends the default ASP.NET Core Identity <see cref="ClaimsPrincipal"/> factory
/// to include application-specific claims in the cookie/token principal.
///
/// <para>
/// The following custom claims are added so that <c>CurrentUserService</c> can
/// reliably read them regardless of which standard claim mapping the JWT Bearer
/// middleware applies:
/// <list type="bullet">
///   <item><see cref="ClaimTypes.NameIdentifier"/> — user ID as <see cref="Guid"/> string.</item>
///   <item><see cref="ClaimTypes.Email"/>          — normalised email address.</item>
///   <item><see cref="JwtRegisteredClaimNames.GivenName"/> — full display name.</item>
/// </list>
/// </para>
///
/// <para>
/// Registered via <c>AddClaimsPrincipalFactory&lt;ApplicationUserClaimsPrincipalFactory&gt;()</c>
/// in <c>IdentityExtensions.AddIdentityServices()</c>. Identity's pipeline calls
/// <see cref="CreateAsync"/> automatically whenever it builds a
/// <see cref="ClaimsPrincipal"/> (sign-in, token validation, etc.).
/// </para>
/// </summary>
public sealed class ApplicationUserClaimsPrincipalFactory
    : UserClaimsPrincipalFactory<ApplicationUser, ApplicationRole>
{
    public ApplicationUserClaimsPrincipalFactory(
        UserManager<ApplicationUser>        userManager,
        RoleManager<ApplicationRole>        roleManager,
        IOptions<IdentityOptions>           options)
        : base(userManager, roleManager, options)
    {
    }

    /// <inheritdoc/>
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        // Ensure the NameIdentifier claim is always the user's Guid —
        // Identity's default may use the string key, but we want a parseable Guid.
        identity.TryRemoveClaim(identity.FindFirst(ClaimTypes.NameIdentifier));
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()));

        // Add email if not already present (Identity omits it by default).
        if (!string.IsNullOrEmpty(user.Email))
            identity.AddClaim(new Claim(ClaimTypes.Email, user.Email));

        // Full display name for UI convenience.
        identity.AddClaim(new Claim(ClaimTypes.GivenName, user.FullName));

        return identity;
    }
}
