using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InventoryManagement.Persistence.Configurations;

/// <summary>
/// Fluent API mapping for InventoryTransaction.
///
/// Key characteristics of this table:
///   - Immutable append-only ledger — no UpdatedAt, no soft delete, no xmin.
///   - ProductSku and ProductName are intentional denormalisations that snapshot
///     the product identity at the time of the transaction. Reports never need
///     to join products for these two high-frequency columns.
///   - Type stored as VARCHAR so the check constraint and query output are
///     self-documenting.
///   - All check constraints live inside the ToTable builder action (EF Core 8).
///   - No navigation properties — all FK references are write-only scalars.
///   - SupplierId is nullable — StockOut transactions have no supplier.
///   - CreatedBy is required — every stock movement has an operator on record.
/// </summary>
public sealed class InventoryTransactionConfiguration : IEntityTypeConfiguration<InventoryTransaction>
{
    public void Configure(EntityTypeBuilder<InventoryTransaction> builder)
    {
        // ── Table + Check Constraints ─────────────────────────────────────────
        builder.ToTable("inventory_transactions", t =>
        {
            // Only the two valid movement directions are accepted.
            t.HasCheckConstraint("chk_txn_type",
                "transaction_type IN ('StockIn','StockOut')");

            // Quantity must be positive — zero-quantity movements are meaningless.
            t.HasCheckConstraint("chk_txn_quantity",
                "quantity > 0");

            // Stock snapshots must be non-negative — the ledger can never record
            // a negative stock level.
            t.HasCheckConstraint("chk_txn_stock_before",
                "stock_before >= 0");

            t.HasCheckConstraint("chk_txn_stock_after",
                "stock_after >= 0");

            // Arithmetic consistency: the database independently verifies that
            // stock_after reflects the correct result of the movement. A bug in
            // the application layer cannot produce an inconsistent ledger row.
            t.HasCheckConstraint("chk_txn_stock_arithmetic",
                "(transaction_type = 'StockIn'  AND stock_after = stock_before + quantity) OR " +
                "(transaction_type = 'StockOut' AND stock_after = stock_before - quantity)");
        });

        // ── Common base-class configuration ───────────────────────────────────
        // InventoryTransaction is append-only: no xmin, no soft delete, no
        // AuditableEntity base class. ConfigureBaseEntity covers PK and
        // DomainEvents ignore — all that is shared with other entities.
        builder.ConfigureBaseEntity();

        // ── Scalar Properties ─────────────────────────────────────────────────

        // Denormalised snapshot of the product SKU at transaction time.
        // Allows transaction history to remain accurate even if the product is
        // soft-deleted or renamed in the future.
        builder.Property(t => t.ProductSku)
            .HasColumnName("product_sku")
            .HasMaxLength(50)  // matches Sku.MaxLength
            .IsRequired();

        builder.Property(t => t.ProductName)
            .HasColumnName("product_name")
            .HasColumnType("varchar(255)")
            .IsRequired();

        // TransactionType enum stored as VARCHAR — human-readable in the DB and
        // safe to rename without re-running a migration that changes integer values.
        builder.Property(t => t.Type)
            .HasColumnName("transaction_type")
            .HasColumnType("varchar(50)")
            .IsRequired()
            .HasConversion<string>();

        builder.Property(t => t.Quantity)
            .HasColumnName("quantity")
            .IsRequired();

        builder.Property(t => t.StockBefore)
            .HasColumnName("stock_before")
            .IsRequired();

        builder.Property(t => t.StockAfter)
            .HasColumnName("stock_after")
            .IsRequired();

        // Reference number is optional — e.g. PO number, GRN, delivery note.
        builder.Property(t => t.ReferenceNumber)
            .HasColumnName("reference_number")
            .HasColumnType("varchar(100)");

        builder.Property(t => t.Notes)
            .HasColumnName("notes")
            .HasColumnType("text");

        // TransactionDate is the business date of the movement (may differ from
        // created_at if a backdated correction is entered).
        builder.Property(t => t.TransactionDate)
            .HasColumnName("transaction_date")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        // ── Audit ─────────────────────────────────────────────────────────────
        // InventoryTransaction has only created_at / created_by — it is immutable.
        // There is no updated_at, updated_by, is_deleted, deleted_at, deleted_by.
        // Errors are corrected by issuing a compensating transaction, never by
        // editing an existing row.

        builder.Property(t => t.CreatedBy)
            .HasColumnName("created_by")
            .IsRequired();

        // created_at is a shadow property — InventoryTransaction inherits only
        // BaseEntity (no AuditableEntity). The interceptor will set this value.
        // Declared here so the column is present in the migration.
        builder.Property<DateTime>("CreatedAt")
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("now()")
            .IsRequired();

        // ── FK scalar columns ─────────────────────────────────────────────────

        builder.Property(t => t.ProductId)
            .HasColumnName("product_id")
            .IsRequired();

        // SupplierId is nullable — StockOut transactions have no supplier.
        builder.Property(t => t.SupplierId)
            .HasColumnName("supplier_id");

        // ── Relationships ─────────────────────────────────────────────────────

        // product_id → products.id ON DELETE RESTRICT
        // Transaction history must never be orphaned. Physically deleting a
        // product is blocked while any transactions reference it. Soft delete
        // on Product avoids triggering this constraint in normal operation.
        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(t => t.ProductId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        // supplier_id → suppliers.id ON DELETE RESTRICT (nullable)
        // Supplier provenance on StockIn records must remain traceable.
        builder.HasOne<Supplier>()
            .WithMany()
            .HasForeignKey(t => t.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        // created_by → users.id ON DELETE RESTRICT
        // Operator accountability — the user who recorded the movement must
        // never be silently deleted.
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(t => t.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        // ── Indexes ───────────────────────────────────────────────────────────

        // Most common query: all movements for a product, newest first.
        builder.HasIndex(t => new { t.ProductId, t.TransactionDate })
            .HasDatabaseName("ix_txn_product_date")
            .IsDescending(false, true); // product_id ASC, transaction_date DESC

        // Date range filtering across all products (reports, dashboard).
        builder.HasIndex(t => t.TransactionDate)
            .HasDatabaseName("ix_txn_transaction_date")
            .IsDescending(true); // transaction_date DESC

        // Dashboard monthly StockIn/StockOut chart aggregations.
        builder.HasIndex(t => new { t.Type, t.TransactionDate })
            .HasDatabaseName("ix_txn_type_date")
            .IsDescending(false, true); // type ASC, transaction_date DESC

        // Per-product per-type movement report.
        builder.HasIndex(t => new { t.ProductId, t.Type, t.TransactionDate })
            .HasDatabaseName("ix_txn_product_type_date")
            .IsDescending(false, false, true); // product_id ASC, type ASC, date DESC

        // Supplier-sourced movement traceability.
        builder.HasIndex(t => t.SupplierId)
            .HasDatabaseName("ix_txn_supplier_id");

        // Filter/audit by operator.
        builder.HasIndex(t => t.CreatedBy)
            .HasDatabaseName("ix_txn_created_by");
    }
}
