using InventoryManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InventoryManagement.Persistence.Configurations;

/// <summary>
/// Fluent API mapping for the AuditLog entity.
///
/// AuditLog is an immutable, append-only compliance record. It does not
/// inherit AuditableEntity or SoftDeleteEntity, and has no concurrency token —
/// rows are never updated after INSERT.
///
/// Key design decisions:
///   - OldValues / NewValues stored as PostgreSQL JSONB for native JSON operators.
///   - Action enum stored as VARCHAR with a CHECK constraint for human readability.
///   - UserId FK uses ON DELETE SET NULL to preserve audit records even after
///     a user is hard-deleted (GDPR erasure removes the user row, not the log).
///   - IpAddress capped at 45 chars (longest IPv6 address with scope ID).
///   - Separate indexes on user_id, action, created_at, and (entity_type, entity_id)
///     cover the most common compliance query predicates without over-indexing.
/// </summary>
public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("audit_logs", t =>
        {
            // Restrict to the eight valid action values stored as strings.
            t.HasCheckConstraint(
                "ck_audit_logs_action",
                "action IN ('Create','Update','Delete','Restore','Login','Logout','StockIn','StockOut')");
        });

        // ── Common BaseEntity plumbing ─────────────────────────────────────────
        // Configures: PK (id, ValueGeneratedNever), Ignore(DomainEvents).
        builder.ConfigureBaseEntity();

        // ── Actor ─────────────────────────────────────────────────────────────

        builder.Property(a => a.UserId)
            .HasColumnName("user_id");

        // Denormalized snapshot of the actor's username at the moment of the action.
        // Preserved even when UserId is nulled by a user deletion.
        builder.Property(a => a.UserName)
            .HasColumnName("user_name")
            .HasMaxLength(256)   // matches ASP.NET Core Identity UserName max
            .IsRequired();

        // ── Action ────────────────────────────────────────────────────────────

        builder.Property(a => a.Action)
            .HasColumnName("action")
            .HasMaxLength(50)
            .HasConversion<string>()
            .IsRequired();

        // ── Subject ───────────────────────────────────────────────────────────

        builder.Property(a => a.EntityType)
            .HasColumnName("entity_type")
            .HasMaxLength(200);

        builder.Property(a => a.EntityId)
            .HasColumnName("entity_id");

        // ── State snapshots ───────────────────────────────────────────────────
        // Stored as PostgreSQL JSONB — enables native JSON operators and GIN indexing.

        builder.Property(a => a.OldValues)
            .HasColumnName("old_values")
            .HasColumnType("jsonb");

        builder.Property(a => a.NewValues)
            .HasColumnName("new_values")
            .HasColumnType("jsonb");

        // ── Request context ───────────────────────────────────────────────────

        // Max 45 chars covers the longest IPv6 address with scope ID.
        builder.Property(a => a.IpAddress)
            .HasColumnName("ip_address")
            .HasMaxLength(45);

        // Raw User-Agent header — no fixed upper bound, stored as TEXT.
        builder.Property(a => a.UserAgent)
            .HasColumnName("user_agent")
            .HasColumnType("text");

        builder.Property(a => a.CorrelationId)
            .HasColumnName("correlation_id")
            .HasMaxLength(100);

        // ── Timestamp ─────────────────────────────────────────────────────────

        builder.Property(a => a.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        // ── Relationships ─────────────────────────────────────────────────────

        // UserId → users.id ON DELETE SET NULL.
        // A deleted user's audit records are retained; only the FK is nulled.
        builder.HasOne(a => a.User)
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        // ── Indexes ───────────────────────────────────────────────────────────

        // "Show all actions by this user."
        builder.HasIndex(a => a.UserId)
            .HasDatabaseName("ix_audit_logs_user_id");

        // "Show all events in this date range."
        builder.HasIndex(a => a.CreatedAt)
            .HasDatabaseName("ix_audit_logs_created_at");

        // "Show all Delete/Login events."
        builder.HasIndex(a => a.Action)
            .HasDatabaseName("ix_audit_logs_action");

        // "Show all changes to this entity."
        builder.HasIndex(a => new { a.EntityType, a.EntityId })
            .HasDatabaseName("ix_audit_logs_entity");
    }
}
