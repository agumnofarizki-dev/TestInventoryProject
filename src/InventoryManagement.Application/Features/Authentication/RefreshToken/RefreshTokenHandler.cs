using InventoryManagement.Application.Common;
using InventoryManagement.Application.Common.Authentication;
using InventoryManagement.Application.Features.Authentication.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InventoryManagement.Application.Features.Authentication.RefreshToken;

public sealed class RefreshTokenHandler : ICommandHandler<RefreshTokenCommand, RefreshTokenResponse>
{
    private readonly IApplicationDbContext       _context;
    private readonly ITokenService               _tokenService;
    private readonly IIdentityService            _identity;
    private readonly IDateTime                   _dateTime;
    private readonly ILogger<RefreshTokenHandler> _logger;

    public RefreshTokenHandler(
        IApplicationDbContext        context,
        ITokenService                tokenService,
        IIdentityService             identity,
        IDateTime                    dateTime,
        ILogger<RefreshTokenHandler> logger)
    {
        _context      = context;
        _tokenService = tokenService;
        _identity     = identity;
        _dateTime     = dateTime;
        _logger       = logger;
    }

    public async Task<Result<RefreshTokenResponse>> Handle(
        RefreshTokenCommand command,
        CancellationToken   cancellationToken)
    {
        var now = _dateTime.UtcNow;

        // ── 1. Locate the presented token ─────────────────────────────────────
        var existingToken = await _context.RefreshTokens
            .SingleOrDefaultAsync(rt => rt.Token == command.RefreshToken, cancellationToken);

        if (existingToken is null)
        {
            _logger.LogWarning(
                "Refresh token attempt with unknown token from IP {IpAddress}",
                command.IpAddress);
            return AuthErrors.InvalidRefreshToken;
        }

        // ── 2. Load the user with all their tokens (needed for aggregate ops) ─
        var user = await _context.Users
            .Include(u => u.RefreshTokens)
            .SingleOrDefaultAsync(u => u.Id == existingToken.UserId, cancellationToken);

        if (user is null || !user.IsActive)
        {
            _logger.LogWarning(
                "Refresh token attempt for missing or inactive user {UserId} from IP {IpAddress}",
                existingToken.UserId,
                command.IpAddress);
            return AuthErrors.InvalidRefreshToken;
        }

        // ── 3. Replay-attack detection ────────────────────────────────────────
        // If the token is revoked, someone has re-used an already-rotated token.
        // The entire token family is revoked; we return a distinctive error so
        // the caller knows all sessions have been terminated.
        if (existingToken.IsRevoked)
        {
            _logger.LogWarning(
                "Replay attack detected: revoked refresh token presented by user {UserId} from IP {IpAddress}. Revoking token family.",
                user.Id,
                command.IpAddress);

            // The aggregate detects IsRevoked → revokes the entire family → returns null.
            // A dummy new-token value is required by the signature but is never persisted.
            user.RotateRefreshToken(
                command.RefreshToken,
                Guid.NewGuid().ToString(), // dummy — revocation path ignores this value
                now.AddDays(1),            // dummy — aggregate returns null, not stored
                command.IpAddress,
                now);
            await _context.SaveChangesAsync(cancellationToken);

            return AuthErrors.RefreshTokenReplayDetected;
        }

        // ── 4. Expiration check ───────────────────────────────────────────────
        if (existingToken.IsExpired)
        {
            _logger.LogInformation(
                "Expired refresh token presented by user {UserId} from IP {IpAddress}",
                user.Id,
                command.IpAddress);
            return AuthErrors.InvalidRefreshToken;
        }

        // ── 5. Get roles ──────────────────────────────────────────────────────
        var roles = await _identity.GetRolesAsync(user);

        // ── 6. Map ApplicationUser → AuthenticatedUser ────────────────────────
        // Token service knows nothing about ApplicationUser or Identity.
        var authUser = new AuthenticatedUser(
            UserId:   user.Id,
            UserName: user.UserName ?? string.Empty,
            Email:    user.Email    ?? string.Empty,
            FullName: user.FullName,
            Roles:    roles);

        // ── 7. Issue new access + refresh tokens ──────────────────────────────
        // AuthenticateAsync generates both tokens and computes expiry from
        // configuration internally — the handler never reads JwtOptions.
        var authResult = await _tokenService.AuthenticateAsync(authUser, cancellationToken);

        // ── 8. Rotate the refresh token in the domain aggregate ───────────────
        var newRefreshToken = user.RotateRefreshToken(
            command.RefreshToken,
            authResult.RefreshToken,
            authResult.RefreshTokenExpiresAt,
            command.IpAddress,
            now);

        if (newRefreshToken is null)
        {
            // Should not reach here (revoked/expired covered above), but guard
            // defensively in case of unexpected aggregate state.
            _logger.LogError(
                "RotateRefreshToken returned null for an apparently active token. UserId={UserId}",
                user.Id);
            return AuthErrors.InvalidRefreshToken;
        }

        // ── 9. Persist ────────────────────────────────────────────────────────
        _context.RefreshTokens.Add(newRefreshToken);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Refresh token rotated for user {UserId} from IP {IpAddress}",
            user.Id,
            command.IpAddress);

        return new RefreshTokenResponse(
            AccessToken:        authResult.AccessToken,
            AccessTokenExpiry:  authResult.ExpiresAt,
            RefreshToken:       authResult.RefreshToken,
            RefreshTokenExpiry: newRefreshToken.ExpiresAt);
    }
}
