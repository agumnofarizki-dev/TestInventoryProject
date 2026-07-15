using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace InventoryManagement.Infrastructure.Identity;

/// <summary>
/// Production implementation of <see cref="IIdentityService"/> that delegates
/// to ASP.NET Core Identity's <see cref="UserManager{TUser}"/>.
///
/// <para>
/// <see cref="Microsoft.AspNetCore.Identity.SignInManager{TUser}"/> is intentionally
/// NOT injected here. <c>SignInManager.PasswordSignInAsync</c> creates a cookie-based
/// sign-in session; because this API is stateless JWT-based, we only need the
/// low-level <c>UserManager.CheckPasswordAsync</c> + lockout tracking, which does
/// not create any session state.
/// </para>
/// </summary>
public sealed class IdentityService : IIdentityService
{
    private readonly UserManager<ApplicationUser> _userManager;

    public IdentityService(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    /// <inheritdoc />
    public async Task<ApplicationUser?> FindUserAsync(
        string usernameOrEmail,
        CancellationToken cancellationToken = default)
    {
        // Prefer e-mail lookup (most users register with an e-mail address).
        // Fall back to username so that users who signed up with a custom
        // username (e.g. an admin seeded without an e-mail) can still log in.
        return await _userManager.FindByEmailAsync(usernameOrEmail)
            ?? await _userManager.FindByNameAsync(usernameOrEmail);
    }

    /// <inheritdoc />
    public async Task<bool> CheckPasswordAsync(ApplicationUser user, string password)
    {
        var valid = await _userManager.CheckPasswordAsync(user, password);

        if (!valid && _userManager.SupportsUserLockout)
        {
            // Register the failed attempt so the lockout counter advances.
            await _userManager.AccessFailedAsync(user);
        }
        else if (valid && _userManager.SupportsUserLockout)
        {
            // Successful login — reset the failed-attempt counter.
            await _userManager.ResetAccessFailedCountAsync(user);
        }

        return valid;
    }

    /// <inheritdoc />
    public async Task<bool> IsLockedOutAsync(ApplicationUser user)
        => _userManager.SupportsUserLockout && await _userManager.IsLockedOutAsync(user);

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetRolesAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        return roles.AsReadOnly();
    }
}
