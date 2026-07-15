using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InventoryManagement.Persistence.Configurations;

/// <summary>
/// Reusable Fluent API building blocks for the entity configuration hierarchy.
///
/// Why extension methods rather than an abstract base class:
///
///   1. IEntityTypeConfiguration&lt;T&gt; is an interface — a base class cannot be
///      forced on it without adding an inheritance constraint that breaks
///      existing configurations or limits future flexibility.
///
///   2. Configurations can compose exactly the blocks they need:
///        - A mutable aggregate calls all four methods.
///        - An append-only entity (InventoryTransaction) calls only ConfigureBaseEntity.
///        - A future entity with a custom concurrency strategy can skip
///          ConfigureXminConcurrencyToken and configure its own.
///
///   3. Individual configuration classes remain readable: the shared logic is
///      tucked behind intention-revealing method names, not inherited invisibly.
///
/// Generic constraints ensure each extension is available only on the
/// applicable part of the domain entity hierarchy.
/// </summary>
public static class EntityTypeBuilderExtensions
{
    /// <summary>
    /// Maps the primary key (id → UUID, ValueGeneratedNever) and ignores the
    /// transient DomainEvents collection. Called by every entity configuration.
    ///
    /// ValueGeneratedNever() — the domain constructor calls Guid.NewGuid(), so
    /// EF Core must not request a database-generated value at INSERT time.
    ///
    /// Ignore(DomainEvents) — the collection is dispatched post-SaveChanges by
    /// IDomainEventDispatcher and must not be mapped to any column.
    /// </summary>
    public static EntityTypeBuilder<T> ConfigureBaseEntity<T>(
        this EntityTypeBuilder<T> builder)
        where T : BaseEntity
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Ignore(e => e.DomainEvents);

        return builder;
    }

    /// <summary>
    /// Maps the PostgreSQL xmin system column (type xid, CLR uint) as an EF Core
    /// concurrency token. Applied to mutable aggregates only: User, Category,
    /// Supplier, Product. NOT applied to append-only entities (InventoryTransaction,
    /// AuditLog) where rows are never updated after INSERT.
    ///
    /// On every UPDATE EF Core appends "AND xmin = @p_xmin". If another transaction
    /// has modified the row, xmin will have changed and EF Core throws
    /// DbUpdateConcurrencyException → the API layer maps this to HTTP 409.
    ///
    /// Zero schema overhead: xmin is a hidden PostgreSQL system column maintained
    /// automatically on every write. No migration column or trigger required.
    /// </summary>
    public static EntityTypeBuilder<T> ConfigureXminConcurrencyToken<T>(
        this EntityTypeBuilder<T> builder)
        where T : BaseEntity
    {
        builder.Property<uint>("xmin")
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        return builder;
    }

    /// <summary>
    /// Maps the four audit columns (created_at, created_by, updated_at, updated_by)
    /// and configures the two write-only FK references to users.
    ///
    /// Both FKs use ON DELETE RESTRICT — a user who created or last modified a
    /// record cannot be physically deleted while that record still references them.
    /// In practice users are only deactivated (is_active = false), so this
    /// constraint is a safety net that never fires in normal operation.
    ///
    /// No navigation properties are declared. These are write-only audit references
    /// that are never loaded via navigation in query handlers.
    /// </summary>
    public static EntityTypeBuilder<T> ConfigureAuditableEntity<T>(
        this EntityTypeBuilder<T> builder)
        where T : AuditableEntity
    {
        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by")
            .IsRequired();

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(e => e.UpdatedBy)
            .HasColumnName("updated_by")
            .IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(e => e.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(e => e.UpdatedBy)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        return builder;
    }

    /// <summary>
    /// Maps the three soft-delete columns (is_deleted, deleted_at, deleted_by)
    /// and configures the deleted_by → users.id ON DELETE SET NULL FK.
    /// Applied to Category, Supplier, and Product.
    ///
    /// ON DELETE SET NULL for deleted_by: if the actor who performed the deletion
    /// is later removed, the deletion fact is preserved via deleted_at (when it
    /// happened) — only the actor reference is nulled. This is preferable to
    /// RESTRICT (which would block user removal) or CASCADE (which would destroy
    /// the deletion record entirely).
    ///
    /// is_deleted defaults to false at the database level so that rows inserted
    /// without an explicit value are automatically treated as active.
    /// </summary>
    public static EntityTypeBuilder<T> ConfigureSoftDeleteEntity<T>(
        this EntityTypeBuilder<T> builder)
        where T : SoftDeleteEntity
    {
        builder.Property(e => e.IsDeleted)
            .HasColumnName("is_deleted")
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(e => e.DeletedAt)
            .HasColumnName("deleted_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(e => e.DeletedBy)
            .HasColumnName("deleted_by");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(e => e.DeletedBy)
            .OnDelete(DeleteBehavior.SetNull);

        // Automatically exclude soft-deleted rows from every standard LINQ query.
        // Handlers that need to reach deleted rows (Delete guard, Restore, admin
        // reporting) must explicitly call .IgnoreQueryFilters() on the IQueryable.
        builder.HasQueryFilter(e => !e.IsDeleted);

        return builder;
    }
}
