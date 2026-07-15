using InventoryManagement.Application.Common;
using InventoryManagement.Application.Common.Authentication;
using InventoryManagement.Application.Features.Authentication.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace InventoryManagement.Application.Features.Authentication.Login;

public sealed class LoginHandler : ICommandHandler<LoginCommand, LoginResponse>
{
    private readonly IIdentityService      _identity;
    private readonly ITokenService         _tokenService;
    private readonly IApplicationDbContext _context;
    private readonly IDateTime             _dateTime;
    private readonly ILogger<LoginHandler> _logger;

    public LoginHandler(
        IIdentityService      identity,
        ITokenService         tokenService,
        IApplicationDbContext context,
        IDateTime             dateTime,
        ILogger<LoginHandler> logger)
    {
        _identity     = identity;
        _tokenService = tokenService;
        _context      = context;
        _dateTime     = dateTime;
        _logger       = logger;
    }

    public async Task<Result<LoginResponse>> Handle(
        LoginCommand      command,
        CancellationToken cancellationToken)
    {
        var now = _dateTime.UtcNow;

        // ── 1. Resolve user (username or e-mail) ──────────────────────────
        var user = await _identity.FindUserAsync(command.UsernameOrEmail, cancellationToken);

        if (user is null)
        {
            // Do NOT reveal that the account does not exist.
            _logger.LogWarning(
                "Login failed: user not found for input '{UsernameOrEmail}' from IP {IpAddress}",
                command.UsernameOrEmail,
                command.IpAddress);
            return AuthErrors.InvalidCredentials;
        }

        // ── 2. Inactive account ───────────────────────────────────────────
        if (!user.IsActive)
        {
            _logger.LogWarning(
                "Login rejected: account {UserId} is inactive (IP: {IpAddress})",
                user.Id,
                command.IpAddress);
            // Return the same generic error — do not reveal the account state.
            return AuthErrors.InvalidCredentials;
        }

        // ── 3. Lockout check ──────────────────────────────────────────────
        if (await _identity.IsLockedOutAsync(user))
        {
            _logger.LogWarning(
                "Login rejected: account {UserId} is locked out (IP: {IpAddress})",
                user.Id,
                command.IpAddress);
            return AuthErrors.AccountLocked;
        }

        // ── 4. Credential verification ────────────────────────────────────
        var passwordValid = await _identity.CheckPasswordAsync(user, command.Password);

        if (!passwordValid)
        {
            _logger.LogWarning(
                "Login failed: wrong password for user {UserId} from IP {IpAddress}",
                user.Id,
                command.IpAddress);
            // Same generic error — no hint that the account exists.
            return AuthErrors.InvalidCredentials;
        }

        // ── 5. Get roles ──────────────────────────────────────────────────
        var roles = await _identity.GetRolesAsync(user);

        // ── 6. Map ApplicationUser → AuthenticatedUser ────────────────────
        // The token service accepts only the application-layer POCO, never the
        // domain entity. This mapping is the only place that bridges the two.
        var authUser = new AuthenticatedUser(
            UserId:   user.Id,
            UserName: user.UserName ?? string.Empty,
            Email:    user.Email    ?? string.Empty,
            FullName: user.FullName,
            Roles:    roles);

        // ── 7. Issue access + refresh tokens ─────────────────────────────
        // AuthenticateAsync generates both tokens and computes all expiry
        // timestamps from configuration — the handler never reads JwtOptions.
        var authResult = await _tokenService.AuthenticateAsync(authUser, cancellationToken);

        // ── 8. Record the refresh token in the domain aggregate ───────────
        var refreshToken = user.AddRefreshToken(
            authResult.RefreshToken,
            authResult.RefreshTokenExpiresAt,
            command.IpAddress,
            command.DeviceName,
            command.UserAgent,
            now);

        // ── 9. Record login ───────────────────────────────────────────────
        user.RecordLogin(command.IpAddress, now);

        // ── 10. Persist ───────────────────────────────────────────────────
        _context.RefreshTokens.Add(refreshToken);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "User {UserId} logged in successfully from IP {IpAddress}",
            user.Id,
            command.IpAddress);

        // ── 11. Build response ────────────────────────────────────────────
        return new LoginResponse(
            AccessToken:        authResult.AccessToken,
            AccessTokenExpiry:  authResult.ExpiresAt,
            RefreshToken:       authResult.RefreshToken,
            RefreshTokenExpiry: refreshToken.ExpiresAt,
            UserId:             user.Id,
            UserName:           user.UserName ?? string.Empty,
            Email:              user.Email    ?? string.Empty,
            FullName:           user.FullName,
            Roles:              roles);
    }
}
