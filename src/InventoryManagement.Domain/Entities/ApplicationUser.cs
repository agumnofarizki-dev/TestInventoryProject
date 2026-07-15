using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Events;
using Microsoft.AspNetCore.Identity;

namespace InventoryManagement.Domain.Entities;

/// <summary>
/// Application user aggregate root — the single user type for both ASP.NET Core
/// Identity and business-domain concerns.
///
/// ──────────────────────────────────────────────────────────────────────────────
/// Why IdentityUser&lt;Guid&gt; inheritance instead of a separate IdentityUser wrapper
/// ──────────────────────────────────────────────────────────────────────────────
/// The alternative — a Domain.User entity alongside an Infrastructure.AppUser —
/// requires a constant synchronisation mapping. Every login, profile update,
/// and password change would need to copy state between two objects that represent
/// the same thing. The mapping adds complexity with no architectural benefit.
///
/// Inheriting IdentityUser&lt;Guid&gt; gives the domain a single, unified type that
/// UserManager&lt;ApplicationUser&gt; and our own Application layer both work with.
///
/// ──────────────────────────────────────────────────────────────────────────────
/// Why Microsoft.Extensions.Identity.Core in the Domain project
/// ──────────────────────────────────────────────────────────────────────────────
/// IdentityUser&lt;TKey&gt; is a POCO model class. It carries no EF Core, database,
/// HTTP, or I/O concerns — it is conceptually no different from a framework DTO.
/// This is the pragmatic dependency boundary that virtually every ASP.NET Core
/// Identity project adopts. Authentication *services* (UserManager, SignInManager,
/// token generation) stay in Infrastructure, which is the true Clean Architecture
/// boundary that matters.
///
/// ──────────────────────────────────────────────────────────────────────────────
/// Domain events
/// ──────────────────────────────────────────────────────────────────────────────
/// ApplicationUser cannot inherit BaseEntity because IdentityUser&lt;Guid&gt; already
/// owns the Id property (initialised to Guid.Empty by default). The domain event
/// infrastructure (private list, RaiseDomainEvent, ClearDomainEvents) is
/// implemented inline — the Infrastructure dispatch path is unchanged because it
/// consumes the same IReadOnlyCollection&lt;IDomainEvent&gt; contract.
///
/// ──────────────────────────────────────────────────────────────────────────────
/// Audit fields
/// ──────────────────────────────────────────────────────────────────────────────
/// ApplicationUser cannot inherit AuditableEntity for the same Id-ownership
/// reason. CreatedAt / CreatedBy / UpdatedAt / UpdatedBy are declared directly.
/// CreatedBy is Guid? (nullable) to allow the bootstrap seed admin to be its own
/// creator — the constructor uses `createdBy ?? Id` as the fallback.
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    private readonly List<IDomainEvent> _domainEvents = new();
    private readonly List<RefreshToken> _refreshTokens = new();

    // ── Business properties (not provided by IdentityUser) ────────────────────

    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;

    /// <summary>URL or relative storage path to the user's avatar. Null when not set.</summary>
    public string? ProfileImage { get; private set; }

    public bool IsActive { get; private set; }
    public DateTime? LastLoginAt { get; private set; }
    public DateTime? DeactivatedAt { get; private set; }
    public Guid? DeactivatedBy { get; private set; }

    // ── Audit fields ──────────────────────────────────────────────────────────

    public DateTime CreatedAt { get; private set; }

    /// <summary>Nullable: bootstrap admin has no prior creator; falls back to self-reference.</summary>
    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }
    public Guid? UpdatedBy { get; private set; }

    // ── Computed ──────────────────────────────────────────────────────────────

    public string FullName => $"{FirstName} {LastName}".Trim();

    // ── Domain event infrastructure ───────────────────────────────────────────

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    private void RaiseDomainEvent(IDomainEvent domainEvent) =>
        _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();

    // ── Navigation ────────────────────────────────────────────────────────────

    /// <summary>
    /// JWT refresh token sessions owned by this user.
    /// Managed exclusively through aggregate-root methods — never mutated directly.
    /// </summary>
    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens.AsReadOnly();

    // AuditLogs navigation is intentionally omitted here.
    // AuditLog.UserId is a nullable reference from the Audit domain.
    // The relationship will be configured in AuditLogConfiguration when
    // that entity's mapping is implemented.

    // ── EF Core constructor (private — EF Core materialises instances here) ───
    private ApplicationUser() { }

    // ── Public constructor ────────────────────────────────────────────────────

    /// <summary>
    /// Creates a new application user.
    /// Sets Id = Guid.NewGuid() because IdentityUser&lt;Guid&gt; initialises Id to
    /// Guid.Empty; we must assign the identity before calling SetCreatedAudit.
    /// </summary>
    public ApplicationUser(
        string firstName,
        string lastName,
        string email,
        Guid? createdBy,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(firstName, nameof(firstName));
        Guard.AgainstNullOrWhiteSpace(lastName, nameof(lastName));
        Guard.AgainstNullOrWhiteSpace(email, nameof(email));

        // IdentityUser.Id defaults to Guid.Empty — assign before audit.
        Id = Guid.NewGuid();

        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        IsActive = true;

        // Normalisation is done by IdentityUser internals (UserManager sets
        // NormalizedEmail / NormalizedUserName). Seed both with the lowercase
        // address so they are correct even before UserManager touches the entity.
        Email = email.Trim().ToLowerInvariant();
        UserName = email.Trim().ToLowerInvariant();

        SetCreatedAudit(createdBy ?? Id, timestamp);
    }

    // ── Auth behaviour ────────────────────────────────────────────────────────

    /// <summary>
    /// Records a successful login timestamp and raises UserLoggedInEvent.
    /// Does not update the audit UpdatedAt — login is an operational event,
    /// not a profile or data mutation.
    /// </summary>
    public void RecordLogin(string? ipAddress, DateTime timestamp)
    {
        LastLoginAt = timestamp;
        RaiseDomainEvent(new UserLoggedInEvent(Id, Email ?? string.Empty, ipAddress));
    }

    /// <summary>
    /// Issues the root refresh token for a new login session.
    /// <see cref="RefreshToken.FamilyId"/> is set to the token's own <c>Id</c>
    /// inside the constructor — no caller-supplied family ID is required.
    /// </summary>
    public RefreshToken AddRefreshToken(
        string tokenValue,
        DateTime expiresAt,
        string? ipAddress,
        string? deviceName,
        string? userAgent,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(tokenValue, nameof(tokenValue));

        var token = new RefreshToken(Id, tokenValue, expiresAt, ipAddress, deviceName, userAgent, timestamp);
        _refreshTokens.Add(token);
        return token;
    }

    /// <summary>
    /// Rotates an active token. If the presented token is already revoked
    /// (replay attack), the entire token family is revoked and null is returned.
    /// </summary>
    public RefreshToken? RotateRefreshToken(
        string oldTokenValue,
        string newTokenValue,
        DateTime expiresAt,
        string? ipAddress,
        DateTime timestamp)
    {
        var oldToken = _refreshTokens.FirstOrDefault(t => t.Token == oldTokenValue);

        if (oldToken is null)
            return null;

        if (oldToken.IsRevoked)
        {
            RevokeEntireTokenFamily(oldToken.FamilyId, ipAddress, timestamp);
            return null;
        }

        if (!oldToken.IsActive)
            return null;

        var newToken = oldToken.Rotate(newTokenValue, expiresAt, ipAddress, timestamp);
        _refreshTokens.Add(newToken);
        return newToken;
    }

    /// <summary>Revokes one session (logout of a single device).</summary>
    public bool RevokeRefreshToken(string tokenValue, string? ipAddress, DateTime timestamp)
    {
        var token = _refreshTokens.FirstOrDefault(t => t.Token == tokenValue);
        if (token is null) return false;

        token.Revoke(ipAddress, timestamp, "Logout");
        RaiseDomainEvent(new UserLoggedOutEvent(Id, Email ?? string.Empty));
        return true;
    }

    // ── Profile mutations ─────────────────────────────────────────────────────

    public void UpdateProfile(
        string firstName,
        string lastName,
        string? profileImage,
        Guid updatedBy,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(firstName, nameof(firstName));
        Guard.AgainstNullOrWhiteSpace(lastName, nameof(lastName));

        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        ProfileImage = profileImage?.Trim();
        SetUpdatedAudit(updatedBy, timestamp);
    }

    /// <summary>
    /// Accepts an already-hashed password (produced by Identity's PasswordHasher
    /// or the Application layer's IPasswordHashingService).
    /// Invalidates all active sessions — existing JWTs cannot be refreshed after
    /// a credential change, forcing re-authentication on all devices.
    /// </summary>
    public void ChangePassword(
        string newPasswordHash,
        string? ipAddress,
        Guid updatedBy,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(newPasswordHash, nameof(newPasswordHash));

        PasswordHash = newPasswordHash;
        SetUpdatedAudit(updatedBy, timestamp);

        foreach (var token in _refreshTokens.Where(t => t.IsActive))
            token.Revoke(ipAddress, timestamp, "PasswordChanged");
    }

    public void Deactivate(Guid deactivatedBy, DateTime timestamp)
    {
        if (!IsActive) return;

        IsActive = false;
        DeactivatedAt = timestamp;
        DeactivatedBy = deactivatedBy;
        SetUpdatedAudit(deactivatedBy, timestamp);

        // Revoke all active sessions — deactivated users cannot continue existing sessions.
        foreach (var token in _refreshTokens.Where(t => t.IsActive))
            token.Revoke(null, timestamp, "AccountDeactivated");
    }

    public void Activate(Guid updatedBy, DateTime timestamp)
    {
        IsActive = true;
        DeactivatedAt = null;
        DeactivatedBy = null;
        SetUpdatedAudit(updatedBy, timestamp);
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    private void SetCreatedAudit(Guid userId, DateTime timestamp)
    {
        CreatedAt = timestamp;
        CreatedBy = userId;
        UpdatedAt = timestamp;
        UpdatedBy = userId;
    }

    private void SetUpdatedAudit(Guid userId, DateTime timestamp)
    {
        UpdatedAt = timestamp;
        UpdatedBy = userId;
    }

    private void RevokeEntireTokenFamily(Guid familyId, string? ipAddress, DateTime timestamp)
    {
        foreach (var token in _refreshTokens.Where(t => t.FamilyId == familyId))
            token.Revoke(ipAddress, timestamp, "ReplayAttackDetected");
    }
}
