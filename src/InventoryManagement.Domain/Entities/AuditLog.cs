using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Enums;

namespace InventoryManagement.Domain.Entities;

/// <summary>
/// An immutable, append-only compliance record that captures every auditable
/// action performed in the system.
///
/// ──────────────────────────────────────────────────────────────────────────────
/// Why AuditLog is immutable
/// ──────────────────────────────────────────────────────────────────────────────
/// An audit log entry represents a fact that happened at a specific point in
/// time. Facts cannot be changed — only new facts can be recorded.
///
/// Allowing updates or soft-deletes on audit records would defeat their purpose:
///
///   Integrity — a mutable audit log can be tampered with after the fact,
///     removing or altering evidence of unauthorized access or data changes.
///     Immutability is the foundation of a trustworthy compliance trail.
///
///   Legal / regulatory compliance — GDPR, SOC 2, HIPAA and similar frameworks
///     require that audit records not be modified or deleted. Append-only storage
///     satisfies these requirements by design.
///
///   Forensics — investigators must be able to reconstruct the exact sequence of
///     events. If records could be altered, the sequence could be fabricated.
///
///   Simplicity — an entity that is never mutated requires no UpdatedAt, no
///     soft-delete flag, no version column, and no concurrency token. The
///     database schema and EF Core configuration are both simpler.
///
/// ──────────────────────────────────────────────────────────────────────────────
/// Why a static factory method instead of a public constructor
/// ──────────────────────────────────────────────────────────────────────────────
/// <see cref="Create"/> makes the intent explicit — the caller is creating a
/// permanent record, not building a mutable object. The private constructor
/// prevents external code from constructing a partially-initialised instance.
/// Guard clauses in <see cref="Create"/> run before the object reaches any
/// consumer, so the invariant "every AuditLog has a non-empty UserName" is
/// enforced at the domain boundary.
///
/// ──────────────────────────────────────────────────────────────────────────────
/// OldValues and NewValues
/// ──────────────────────────────────────────────────────────────────────────────
/// These are serialized JSON strings produced by the Application layer before
/// calling <see cref="Create"/>. The Domain entity stores the string opaquely —
/// it has no knowledge of serialization. This keeps the Domain layer free of any
/// JSON or infrastructure dependency while still capturing the full before/after
/// state for JSONB storage in PostgreSQL.
/// </summary>
public sealed class AuditLog : BaseEntity
{
    // ── Actor ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// ID of the user who performed the action.
    /// Nullable — null for system-initiated actions (background jobs, seed data)
    /// and when a user record has been hard-deleted.
    /// FK configured as ON DELETE SET NULL so the log entry is preserved even
    /// after the user is removed.
    /// </summary>
    public Guid? UserId { get; private set; }

    /// <summary>
    /// Denormalized snapshot of the actor's username at the moment of the action.
    /// Preserved even when the <see cref="UserId"/> FK is nulled out by a user
    /// deletion — a JOIN to <c>users</c> would return the current name, not the
    /// historical one. Non-empty by invariant (enforced in <see cref="Create"/>).
    /// </summary>
    public string UserName { get; private set; } = string.Empty;

    /// <summary>
    /// EF Core navigation to the acting user.
    /// Null when <see cref="UserId"/> is null (system action or deleted user).
    /// Populated when the query includes <c>.Include(a =&gt; a.User)</c>.
    /// </summary>
    public ApplicationUser? User { get; private set; }

    // ── Action ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Type of operation that was performed.
    /// Stored as a VARCHAR in PostgreSQL with a CHECK constraint.
    /// </summary>
    public AuditAction Action { get; private set; }

    // ── Subject ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Service-scoped type name of the entity that was acted upon.
    /// Convention: <c>"catalog.Product"</c>, <c>"catalog.Category"</c>,
    /// <c>"inventory.Transaction"</c>, <c>"identity.User"</c>.
    /// The service prefix makes the owning bounded context immediately identifiable
    /// and future-proofs the schema for a microservices migration.
    /// Null for Login / Logout actions that are not entity-scoped.
    /// </summary>
    public string? EntityType { get; private set; }

    /// <summary>
    /// Primary key of the entity that was acted upon.
    /// Null for Login / Logout (no entity context) and for bulk actions where
    /// a single row ID does not apply.
    /// </summary>
    public Guid? EntityId { get; private set; }

    // ── State snapshots ───────────────────────────────────────────────────────

    /// <summary>
    /// JSON snapshot of the entity's state <em>before</em> the change.
    /// Null for Create and Login/Logout actions (no prior state).
    /// Serialized by the Application layer before calling <see cref="Create"/>.
    /// Maps to a JSONB column — schema evolution never requires an ALTER TABLE.
    /// </summary>
    public string? OldValues { get; private set; }

    /// <summary>
    /// JSON snapshot of the entity's state <em>after</em> the change.
    /// Null for Delete and Login/Logout actions (no resulting state).
    /// Serialized by the Application layer before calling <see cref="Create"/>.
    /// </summary>
    public string? NewValues { get; private set; }

    // ── Request context ───────────────────────────────────────────────────────

    /// <summary>
    /// IPv4 or IPv6 address of the client that triggered the action.
    /// Max 45 characters covers the longest IPv6 with scope ID.
    /// Nullable — may be unavailable for non-HTTP callers or system actions.
    /// Indexed for security forensics: "show all actions from this IP address."
    /// </summary>
    public string? IpAddress { get; private set; }

    /// <summary>
    /// Raw <c>User-Agent</c> HTTP header from the request.
    /// Stored verbatim — not parsed at the domain level.
    /// Useful for forensic analysis: identifying automated attacks, unusual
    /// clients, or the browser/device used during a security incident.
    /// Nullable — absent for non-browser clients and system actions.
    /// </summary>
    public string? UserAgent { get; private set; }

    /// <summary>
    /// Correlation ID from the HTTP request (typically from the
    /// <c>X-Correlation-Id</c> header or ASP.NET Core's <c>Activity.TraceId</c>).
    /// Links all audit entries, log lines, and distributed trace spans that
    /// belong to the same end-to-end request. Invaluable for incident
    /// investigation across multiple services and log sinks.
    /// Nullable — may be absent for internal / background operations.
    /// </summary>
    public string? CorrelationId { get; private set; }

    // ── Timestamp ─────────────────────────────────────────────────────────────

    /// <summary>
    /// UTC timestamp of when the action occurred. Set once at creation.
    /// Never mutated — see class-level documentation for the immutability rationale.
    /// </summary>
    public DateTime CreatedAt { get; private set; }

    // ── EF Core constructor ───────────────────────────────────────────────────

    /// <summary>Required by EF Core — never call directly.</summary>
    private AuditLog() { }

    // ── Static factory ────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a new, fully-initialised audit log entry.
    /// This is the only way to construct an <see cref="AuditLog"/> — the
    /// private constructor prevents partial initialisation.
    /// </summary>
    /// <param name="userId">The acting user's ID, or null for system actions.</param>
    /// <param name="userName">Snapshot of the actor's username. Must not be empty.</param>
    /// <param name="action">The type of operation that was performed.</param>
    /// <param name="entityType">Service-scoped entity type name (e.g., <c>"catalog.Product"</c>). Null for Login/Logout.</param>
    /// <param name="entityId">PK of the affected entity. Null for Login/Logout.</param>
    /// <param name="oldValues">JSON state before the change. Null for Create.</param>
    /// <param name="newValues">JSON state after the change. Null for Delete.</param>
    /// <param name="ipAddress">Client IP address. Null for system actions.</param>
    /// <param name="userAgent">Raw User-Agent header. Null for system actions.</param>
    /// <param name="correlationId">Request correlation / trace ID. Null when unavailable.</param>
    /// <param name="createdAt">UTC timestamp of the action.</param>
    public static AuditLog Create(
        Guid? userId,
        string userName,
        AuditAction action,
        string? entityType,
        Guid? entityId,
        string? oldValues,
        string? newValues,
        string? ipAddress,
        string? userAgent,
        string? correlationId,
        DateTime createdAt)
    {
        Guard.AgainstNullOrWhiteSpace(userName, nameof(userName));

        // Object-initializer within the same class — private setters are accessible.
        return new AuditLog
        {
            UserId = userId,
            UserName = userName,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            OldValues = oldValues,
            NewValues = newValues,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            CorrelationId = correlationId,
            CreatedAt = createdAt
        };
    }
}
