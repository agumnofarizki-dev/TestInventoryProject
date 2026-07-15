using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Exceptions;

namespace InventoryManagement.Domain.Entities;

/// <summary>
/// A child entity of the <see cref="ApplicationUser"/> aggregate root.
/// Represents a single refresh token issued alongside a JWT access token.
///
/// ──────────────────────────────────────────────────────────────────────────────
/// Why a custom entity instead of AspNetUserTokens
/// ──────────────────────────────────────────────────────────────────────────────
/// <c>AspNetUserTokens</c> is a generic key-value store: <c>(UserId, LoginProvider,
/// Name) → Value</c>. It is designed for single-value tokens such as email
/// confirmation codes, password-reset links, and two-factor seeds. Its schema
/// cannot express the requirements below.
///
/// <list type="bullet">
///   <item><b>Refresh Token Rotation</b> — rotation creates a <em>chain</em> of rows
///   linked by <c>FamilyId</c>. AspNetUserTokens stores exactly one value per
///   <c>(UserId, LoginProvider, Name)</c> triple; multiple rotations per session
///   are impossible without fabricating artificial key values.</item>
///
///   <item><b>Multiple Devices</b> — each device needs an independent row with its
///   own expiry, device metadata, and revocation state. The fixed triple primary
///   key makes this fragile and unqueryable.</item>
///
///   <item><b>Replay Attack Protection (Family Revocation)</b> — detecting a replay
///   requires querying all tokens that share <c>FamilyId</c> and revoking them
///   atomically:
///   <c>UPDATE refresh_tokens SET revoked_at = now() WHERE family_id = $1</c>.
///   AspNetUserTokens has no family concept.</item>
///
///   <item><b>Security Audit Trail</b> — <c>RevokedByIp</c>, <c>ReasonRevoked</c>,
///   <c>DeviceName</c>, and <c>UserAgent</c> give the security team actionable
///   forensics after an incident. AspNetUserTokens stores a single opaque value.</item>
///
///   <item><b>Logout From All Devices</b> — requires a query over all active tokens
///   for a user. AspNetUserTokens offers no efficient, structured path to this.</item>
/// </list>
///
/// ──────────────────────────────────────────────────────────────────────────────
/// Token family and replay attack protection
/// ──────────────────────────────────────────────────────────────────────────────
/// Every token issued for a login session shares the same <c>FamilyId</c>.
/// On the first login, <c>FamilyId</c> is set to the token's own <c>Id</c> — it
/// is the root of a new family. On every subsequent rotation the replacement
/// inherits the parent's <c>FamilyId</c>.
///
/// If a token that has already been rotated (and therefore revoked) is presented
/// again, <see cref="ApplicationUser.RotateRefreshToken"/> detects
/// <c>IsRevoked = true</c> and calls <c>RevokeEntireTokenFamily</c>, invalidating
/// every token in the chain atomically. This forces the user to log in again on
/// all devices — the correct response to a stolen-token replay.
///
/// ──────────────────────────────────────────────────────────────────────────────
/// Aggregate boundary
/// ──────────────────────────────────────────────────────────────────────────────
/// All state transitions (<see cref="Rotate"/>, <see cref="Revoke"/>) are
/// <c>internal</c> — only <see cref="ApplicationUser"/> aggregate-root methods
/// may call them. The Application layer never mutates a <c>RefreshToken</c> directly.
/// </summary>
public sealed class RefreshToken : BaseEntity
{
    // ── Identity and session ownership ────────────────────────────────────────

    /// <summary>
    /// Foreign key to <c>users.id</c>. Never null — a token cannot exist without
    /// an owner. Configured with <c>ON DELETE CASCADE</c> so tokens are removed
    /// when a user is hard-deleted (GDPR erasure).
    /// </summary>
    public Guid UserId { get; private set; }

    /// <summary>
    /// Groups all tokens that belong to the same login session.
    /// Equals <see cref="BaseEntity.Id"/> on the first token in a session; every
    /// subsequent rotation copies the parent's <c>FamilyId</c>.
    ///
    /// Used for O(1) session-wide revocation during replay attack detection:
    /// <c>UPDATE refresh_tokens SET revoked_at = now() WHERE family_id = $1</c>.
    /// </summary>
    public Guid FamilyId { get; private set; }

    // ── Token value ───────────────────────────────────────────────────────────

    /// <summary>
    /// The opaque token string presented by the client on every access-token
    /// refresh. Stored as a high-entropy random value (e.g., 64-byte Base64Url).
    /// Unique across the entire table — every auth lookup is an index scan on
    /// this column.
    /// </summary>
    public string Token { get; private set; } = string.Empty;

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Point in time after which the token may not be used regardless of its
    /// revocation state. Typically 7 days from issuance.
    /// Active condition: <c>RevokedAt IS NULL AND ExpiresAt &gt; now()</c>.
    /// </summary>
    public DateTime ExpiresAt { get; private set; }

    /// <summary>When the token was issued. Set once at construction — never mutated.</summary>
    public DateTime CreatedAt { get; private set; }

    // ── Origin metadata ───────────────────────────────────────────────────────

    /// <summary>
    /// IPv4 or IPv6 address of the client that created this token.
    /// Max 45 characters supports the longest IPv6 with scope ID.
    /// Nullable — may be unavailable behind certain proxies.
    /// </summary>
    public string? CreatedByIp { get; private set; }

    /// <summary>
    /// Human-readable device label supplied by the client at login time
    /// (e.g., <c>"iPhone 14 Pro"</c>, <c>"Chrome on Windows 11"</c>).
    /// Enables the user to identify and revoke individual sessions.
    /// Nullable — not all clients supply this information.
    /// </summary>
    public string? DeviceName { get; private set; }

    /// <summary>
    /// Raw <c>User-Agent</c> HTTP header captured at token creation.
    /// Stored verbatim for security forensics. Not parsed at the domain level.
    /// Nullable — may be absent from non-browser clients.
    /// </summary>
    public string? UserAgent { get; private set; }

    // ── Revocation ────────────────────────────────────────────────────────────

    /// <summary>
    /// Timestamp of revocation. <c>NULL</c> means the token has not been
    /// explicitly revoked. A token is active only when this is null AND it has
    /// not expired.
    ///
    /// Set by both <see cref="Rotate"/> (rotation revokes the old token) and
    /// <see cref="Revoke"/> (explicit logout or security response).
    /// </summary>
    public DateTime? RevokedAt { get; private set; }

    /// <summary>
    /// IPv4 or IPv6 address of the request that triggered revocation.
    /// Nullable — may be null for server-initiated revocations (e.g., account
    /// deactivation) where there is no inbound request IP.
    /// </summary>
    public string? RevokedByIp { get; private set; }

    /// <summary>
    /// Machine-readable reason the token was revoked.
    /// Well-known values: <c>"Rotation"</c>, <c>"Logout"</c>,
    /// <c>"ReplayAttackDetected"</c>, <c>"PasswordChanged"</c>,
    /// <c>"AccountDeactivated"</c>.
    /// Nullable — null while the token is still active.
    /// </summary>
    public string? ReasonRevoked { get; private set; }

    // ── Rotation chain ────────────────────────────────────────────────────────

    /// <summary>
    /// Value of the token that superseded this one after rotation.
    /// <c>NULL</c> until this token is rotated. Enables fast client-side chain
    /// traversal without a JOIN.
    /// </summary>
    public string? ReplacedByToken { get; private set; }

    /// <summary>
    /// <c>Id</c> of the <see cref="RefreshToken"/> row that superseded this one.
    /// Self-referential FK (<c>refresh_tokens.replaced_by_id → refresh_tokens.id</c>)
    /// configured with <c>ON DELETE SET NULL</c> so the ancestor's forensic data
    /// is preserved when intermediate tokens are cleaned up.
    /// <c>NULL</c> until this token is rotated.
    /// </summary>
    public Guid? ReplacedById { get; private set; }

    // ── Navigation ────────────────────────────────────────────────────────────

    /// <summary>
    /// EF Core navigation back to the owning <see cref="ApplicationUser"/>.
    /// Populated when the query includes <c>.Include(rt =&gt; rt.ApplicationUser)</c>.
    /// Useful for security audit queries that need the user's email or username
    /// alongside the token metadata.
    /// </summary>
    public ApplicationUser ApplicationUser { get; private set; } = null!;

    // ── Computed ─────────────────────────────────────────────────────────────

    /// <summary>Returns <c>true</c> when <see cref="ExpiresAt"/> is in the past.</summary>
    public bool IsExpired => DateTime.UtcNow >= ExpiresAt;

    /// <summary>
    /// Returns <c>true</c> when <see cref="RevokedAt"/> has been set — regardless of
    /// whether the revocation was caused by rotation, logout, or a security event.
    /// </summary>
    public bool IsRevoked => RevokedAt is not null;

    /// <summary>
    /// The primary gate for deciding whether a token may be used.
    /// Returns <c>true</c> only when the token is neither revoked nor expired.
    /// </summary>
    public bool IsActive => !IsRevoked && !IsExpired;

    // ── EF Core constructor ───────────────────────────────────────────────────

    /// <summary>Required by EF Core — never call directly.</summary>
    private RefreshToken() { }

    // ── Public constructor: new login session ─────────────────────────────────

    /// <summary>
    /// Creates the root token for a brand-new login session.
    /// <see cref="FamilyId"/> is set to <see cref="BaseEntity.Id"/> — this token
    /// IS the family root. All tokens issued by rotating this one will inherit
    /// the same <c>FamilyId</c>.
    /// </summary>
    /// <param name="userId">The owning user's ID.</param>
    /// <param name="token">The opaque token string (caller must ensure uniqueness).</param>
    /// <param name="expiresAt">Absolute expiry — typically <c>UTC now + 7 days</c>.</param>
    /// <param name="createdByIp">Client IP address at login time.</param>
    /// <param name="deviceName">Optional human-readable device label from the client.</param>
    /// <param name="userAgent">Raw <c>User-Agent</c> header from the login request.</param>
    /// <param name="timestamp">Current UTC timestamp.</param>
    internal RefreshToken(
        Guid userId,
        string token,
        DateTime expiresAt,
        string? createdByIp,
        string? deviceName,
        string? userAgent,
        DateTime timestamp)
    {
        UserId = userId;
        FamilyId = Id;   // This token IS the family root — no external familyId needed.
        Token = token;
        ExpiresAt = expiresAt;
        CreatedByIp = createdByIp;
        DeviceName = deviceName;
        UserAgent = userAgent;
        CreatedAt = timestamp;
    }

    /// <summary>
    /// Private constructor used by <see cref="Rotate"/> to create the replacement
    /// token inside the same session family.
    /// </summary>
    private RefreshToken(
        Guid userId,
        Guid familyId,
        string token,
        DateTime expiresAt,
        string? createdByIp,
        string? deviceName,
        string? userAgent,
        DateTime timestamp)
    {
        UserId = userId;
        FamilyId = familyId;
        Token = token;
        ExpiresAt = expiresAt;
        CreatedByIp = createdByIp;
        DeviceName = deviceName;
        UserAgent = userAgent;
        CreatedAt = timestamp;
    }

    // ── Domain behaviour ──────────────────────────────────────────────────────

    /// <summary>
    /// Rotates this token: atomically revokes it and returns the replacement.
    ///
    /// Atomicity is critical for replay attack detection. After rotation, this
    /// token has <see cref="IsRevoked"/> = <c>true</c>. If an attacker captures the
    /// old token value and presents it again, <see cref="ApplicationUser.RotateRefreshToken"/>
    /// detects <c>IsRevoked</c> and revokes the entire token family.
    ///
    /// The replacement inherits <see cref="FamilyId"/>, <see cref="DeviceName"/>,
    /// and <see cref="UserAgent"/> — it belongs to the same session and device.
    /// </summary>
    /// <param name="newTokenValue">Caller-generated opaque token value for the replacement.</param>
    /// <param name="expiresAt">Expiry for the new token.</param>
    /// <param name="ipAddress">Client IP address at rotation time.</param>
    /// <param name="timestamp">Current UTC timestamp.</param>
    /// <returns>The newly created replacement token, ready to be added to the user's collection.</returns>
    /// <exception cref="DomainException">Thrown if this token is not active.</exception>
    internal RefreshToken Rotate(
        string newTokenValue,
        DateTime expiresAt,
        string? ipAddress,
        DateTime timestamp)
    {
        if (!IsActive)
            throw new DomainException("Cannot rotate an inactive refresh token.");

        var replacement = new RefreshToken(
            UserId,
            FamilyId,        // same family — same login session
            newTokenValue,
            expiresAt,
            ipAddress,
            DeviceName,      // inherit device context — same physical device
            UserAgent,       // inherit user-agent — same client
            timestamp);

        // Revoke atomically with replacement creation.
        // IsRevoked = true after this point — replay reuse will trigger family revocation.
        RevokedAt = timestamp;
        RevokedByIp = ipAddress;
        ReasonRevoked = "Rotation";
        ReplacedByToken = newTokenValue;
        ReplacedById = replacement.Id;

        return replacement;
    }

    /// <summary>
    /// Explicitly revokes this token without creating a replacement.
    /// Used for logout (single device), logout-all (account-level), account
    /// deactivation, password changes, and security-forced revocations.
    /// </summary>
    /// <param name="revokedByIp">
    /// Client IP at revocation time. <c>null</c> for server-initiated revocations
    /// (deactivation, password change) where there is no inbound request IP.
    /// </param>
    /// <param name="timestamp">Current UTC timestamp.</param>
    /// <param name="reasonRevoked">
    /// Machine-readable reason. Recommended values: <c>"Logout"</c>,
    /// <c>"ReplayAttackDetected"</c>, <c>"PasswordChanged"</c>,
    /// <c>"AccountDeactivated"</c>.
    /// </param>
    internal void Revoke(string? revokedByIp, DateTime timestamp, string? reasonRevoked = null)
    {
        RevokedAt = timestamp;
        RevokedByIp = revokedByIp;
        ReasonRevoked = reasonRevoked;
    }
}
