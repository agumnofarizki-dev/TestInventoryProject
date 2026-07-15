using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InventoryManagement.Application.Features.Authentication.Logout;

public sealed class LogoutHandler : ICommandHandler<LogoutCommand>
{
    private readonly IApplicationDbContext   _context;
    private readonly IDateTime               _dateTime;
    private readonly ILogger<LogoutHandler>  _logger;

    public LogoutHandler(
        IApplicationDbContext   context,
        IDateTime               dateTime,
        ILogger<LogoutHandler>  logger)
    {
        _context  = context;
        _dateTime = dateTime;
        _logger   = logger;
    }

    public async Task<Result> Handle(
        LogoutCommand     command,
        CancellationToken cancellationToken)
    {
        var now = _dateTime.UtcNow;

        // ── 1. Locate the presented token ─────────────────────────────────────
        // A token not found is treated as a silent success — the desired end
        // state (token is invalid) is already satisfied, and returning an error
        // would let callers determine whether a token value ever existed.
        var existingToken = await _context.RefreshTokens
            .SingleOrDefaultAsync(rt => rt.Token == command.RefreshToken, cancellationToken);

        if (existingToken is null)
        {
            _logger.LogInformation(
                "Logout called with unknown refresh token from IP {IpAddress} — no action needed",
                command.IpAddress);
            return Result.Success();
        }

        // ── 2. Load the user with their token collection ───────────────────────
        var user = await _context.Users
            .Include(u => u.RefreshTokens)
            .SingleOrDefaultAsync(u => u.Id == existingToken.UserId, cancellationToken);

        if (user is null)
        {
            // Token exists but user does not — data inconsistency; treat as success.
            _logger.LogWarning(
                "Logout: refresh token {TokenId} references non-existent user {UserId}",
                existingToken.Id,
                existingToken.UserId);
            return Result.Success();
        }

        // ── 3. Already revoked — idempotent success ────────────────────────────
        if (existingToken.IsRevoked)
        {
            _logger.LogInformation(
                "Logout: refresh token {TokenId} for user {UserId} was already revoked",
                existingToken.Id,
                user.Id);
            return Result.Success();
        }

        // ── 4. Revoke via the aggregate ────────────────────────────────────────
        user.RevokeRefreshToken(command.RefreshToken, command.IpAddress, now);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "User {UserId} logged out from IP {IpAddress}",
            user.Id,
            command.IpAddress);

        return Result.Success();
    }
}
