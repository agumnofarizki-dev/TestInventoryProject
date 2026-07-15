using InventoryManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InventoryManagement.Persistence.Configurations;

/// <summary>
/// Fluent API configuration for the <see cref="RefreshToken"/> entity.
///
/// ── Table: refresh_tokens ────────────────────────────────────────────────────
///
/// Security design summary:
///
///   Token uniqueness  — UNIQUE index on `token` prevents duplicate issuance and
///     makes every validation lookup an O(log n) index scan rather than a
///     full-table scan.
///
///   Family revocation — Index on `family_id` makes the "revoke entire session
///     chain on replay attack" query a single indexed write:
///       UPDATE refresh_tokens SET revoked_at = $1 WHERE family_id = $2
///
///   Active token lookup — Partial composite index on (user_id, revoked_at,
///     expires_at) covers the most common query: "give me this user's active
///     tokens." Because most rows become inactive quickly, a partial index
///     (WHERE revoked_at IS NULL) would be even tighter but is omitted here
///     to keep the index definition database-agnostic.
///
///   Cascade delete — Tokens are owned by their user. When a user is hard-deleted
///     (rare, mostly GDPR erasure), all their tokens are deleted atomically.
///     Soft delete is not used on RefreshToken — expired/revoked tokens should
///     be periodically cleaned up by a background job.
///
///   Self-referential replaced_by_id — SET NULL preserves the rotation chain
///     history even when intermediate tokens are cleaned up. Forensic queries
///     can still traverse forward from a compromised token's `replaced_by_id`
///     as long as the replacement row still exists.
/// </summary>
internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        // ── Common BaseEntity plumbing ─────────────────────────────────────────
        // Configures: PK (id, ValueGeneratedNever), Ignore(DomainEvents)
        builder.ConfigureBaseEntity();

        builder.ToTable("refresh_tokens");

        // ── Relationship: RefreshToken → ApplicationUser ───────────────────────
        // Configured from the dependent side (RefreshToken owns UserId FK).
        // WithMany uses the navigation on ApplicationUser so EF Core links the
        // backing-field collection configured in ApplicationUserConfiguration.
        builder.HasOne(rt => rt.ApplicationUser)
            .WithMany(u => u.RefreshTokens)
            .HasForeignKey(rt => rt.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // ── Core token columns ────────────────────────────────────────────────

        builder.Property(rt => rt.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        // The opaque token string — high entropy, never reused.
        // 512 characters accommodates large Base64Url-encoded values with room
        // to spare; typical 64-byte random token = 86 Base64Url characters.
        builder.Property(rt => rt.Token)
            .HasColumnName("token")
            .HasMaxLength(512)
            .IsRequired();

        // UUID stored as PostgreSQL `uuid` type via Guid CLR type.
        // All tokens in one session share the same FamilyId for replay protection.
        builder.Property(rt => rt.FamilyId)
            .HasColumnName("family_id")
            .IsRequired();

        builder.Property(rt => rt.ExpiresAt)
            .HasColumnName("expires_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(rt => rt.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        // ── Origin metadata ───────────────────────────────────────────────────

        // Max 45 chars: longest IPv6 with scope ID is 45 characters.
        builder.Property(rt => rt.CreatedByIp)
            .HasColumnName("created_by_ip")
            .HasMaxLength(45);

        builder.Property(rt => rt.DeviceName)
            .HasColumnName("device_name")
            .HasMaxLength(255);

        // TEXT — user-agent strings have no fixed upper bound.
        builder.Property(rt => rt.UserAgent)
            .HasColumnName("user_agent")
            .HasColumnType("text");

        // ── Revocation ────────────────────────────────────────────────────────

        builder.Property(rt => rt.RevokedAt)
            .HasColumnName("revoked_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(rt => rt.RevokedByIp)
            .HasColumnName("revoked_by_ip")
            .HasMaxLength(45);

        // Well-known values: Logout, Rotation, ReplayAttackDetected,
        // PasswordChanged, AccountDeactivated, AdminRevoke.
        builder.Property(rt => rt.ReasonRevoked)
            .HasColumnName("reason_revoked")
            .HasMaxLength(100);

        // ── Rotation chain ────────────────────────────────────────────────────

        builder.Property(rt => rt.ReplacedByToken)
            .HasColumnName("replaced_by_token")
            .HasMaxLength(512);

        builder.Property(rt => rt.ReplacedById)
            .HasColumnName("replaced_by_id");

        // Self-referential FK: a rotated token points to its successor.
        // SET NULL: if the successor row is cleaned up, the pointer is cleared
        // but the ancestor row (and its forensic data) is preserved.
        builder.HasOne<RefreshToken>()
            .WithMany()
            .HasForeignKey(rt => rt.ReplacedById)
            .OnDelete(DeleteBehavior.SetNull);

        // ── Ignored computed properties ───────────────────────────────────────
        // IsRevoked, IsExpired, IsActive are pure C# expressions — not columns.
        builder.Ignore(rt => rt.IsRevoked);
        builder.Ignore(rt => rt.IsExpired);
        builder.Ignore(rt => rt.IsActive);

        // ── Indexes ───────────────────────────────────────────────────────────

        // Primary token-validation path: client presents token → look up row.
        builder.HasIndex(rt => rt.Token)
            .IsUnique()
            .HasDatabaseName("ix_refresh_tokens_token_unique");

        // Used when loading all tokens for a user (session management, logout-all).
        builder.HasIndex(rt => rt.UserId)
            .HasDatabaseName("ix_refresh_tokens_user_id");

        // Replay attack response: revoke entire session family by FamilyId.
        builder.HasIndex(rt => rt.FamilyId)
            .HasDatabaseName("ix_refresh_tokens_family_id");

        // Active-token lookup: "give me this user's unrevoked, unexpired tokens."
        // Covers the WHERE clause: user_id = $1 AND revoked_at IS NULL AND expires_at > now()
        // Partial filter keeps the index small — revoked/expired rows are excluded.
        builder.HasIndex(rt => new { rt.UserId, rt.RevokedAt, rt.ExpiresAt })
            .HasDatabaseName("ix_refresh_tokens_user_active")
            .HasFilter("revoked_at IS NULL");
    }
}
