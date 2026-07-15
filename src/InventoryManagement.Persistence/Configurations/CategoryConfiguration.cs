using InventoryManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InventoryManagement.Persistence.Configurations;

/// <summary>
/// Fluent API mapping for the Category aggregate root.
///
/// Conventions match ProductConfiguration exactly:
///   - snake_case column names throughout.
///   - Soft delete fields (is_deleted / deleted_at / deleted_by) from SoftDeleteEntity.
///   - Audit fields (created_at/by, updated_at/by) from AuditableEntity.
///   - Three write-only FK references to users — no navigation properties.
///   - Optimistic concurrency via PostgreSQL xmin shadow property.
///   - DomainEvents collection explicitly ignored.
///
/// Category is a simple aggregate root with no child entities and no value-object
/// properties, so there are no HasConversion or backing-field configurations here.
/// </summary>
public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        // ── Table ─────────────────────────────────────────────────────────────
        // No database-level check constraints are needed for categories —
        // the only invariants (name length, non-empty) are enforced in the
        // domain constructor and Guard clauses.
        builder.ToTable("categories");

        // ── Common base-class configuration ───────────────────────────────────
        builder
            .ConfigureBaseEntity()
            .ConfigureXminConcurrencyToken()
            .ConfigureAuditableEntity()
            .ConfigureSoftDeleteEntity();

        // ── Scalar Properties ─────────────────────────────────────────────────

        // name varchar(100) NOT NULL
        // Domain enforces max length 100 via Guard.AgainstExceedsLength.
        // The column type mirrors that constraint at the database level.
        builder.Property(c => c.Name)
            .HasColumnName("name")
            .HasColumnType("varchar(100)")
            .IsRequired();

        // description TEXT NULL
        builder.Property(c => c.Description)
            .HasColumnName("description")
            .HasColumnType("text");

        // ── Relationships ─────────────────────────────────────────────────────

        // ── Indexes ───────────────────────────────────────────────────────────

        // Partial unique: category name is unique only among active categories.
        // A soft-deleted category's name can be reused by a new active category
        // without violating the constraint.
        builder.HasIndex(c => c.Name)
            .HasDatabaseName("uix_categories_name_active")
            .HasFilter("is_deleted = false")
            .IsUnique();
    }
}
