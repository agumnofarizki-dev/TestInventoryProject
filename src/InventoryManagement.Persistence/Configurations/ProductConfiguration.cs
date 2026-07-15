using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.Enums;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InventoryManagement.Persistence.Configurations;

/// <summary>
/// Fluent API mapping for the Product aggregate root.
///
/// Conventions used throughout:
///   - All column names are snake_case to match PostgreSQL convention.
///   - Value objects are flattened to scalar columns via HasConversion.
///   - Enums are stored as VARCHAR so the database is human-readable and
///     migration-safe when enum members are renamed.
///   - Private backing fields are declared explicitly to avoid relying on
///     EF Core's field-name heuristics across runtime versions.
///   - No navigation properties are defined on Product for audit FKs
///     (created_by, updated_by, deleted_by) — these are write-only scalar
///     references that never need eager/lazy loading.
/// </summary>
public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        // ── Table + Check Constraints ─────────────────────────────────────────
        // EF Core 8 best practice: configure table-level constraints inside the
        // ToTable builder action rather than via the now-obsolete standalone
        // HasCheckConstraint() overloads on EntityTypeBuilder.
        builder.ToTable("products", t =>
        {
            // purchase_price must never be negative (Money value object already
            // enforces this, but the DB constraint is a belt-and-suspenders guard).
            t.HasCheckConstraint("chk_products_purchase_price", "purchase_price >= 0");

            // selling_price must be >= purchase_price (no loss-making sales at DB level).
            t.HasCheckConstraint("chk_products_selling_price", "selling_price >= purchase_price");

            // Current stock can never go negative (enforced by Product.StockOut too).
            t.HasCheckConstraint("chk_products_current_stock", "current_stock >= 0");

            // Low-stock threshold is a non-negative alert level.
            t.HasCheckConstraint("chk_products_minimum_stock", "minimum_stock >= 0");

            // Only the three valid lifecycle statuses are allowed.
            t.HasCheckConstraint("chk_products_status", "status IN ('Active','Inactive','Discontinued')");
        });

        // ── Common base-class configuration ───────────────────────────────────
        // Shared across every SoftDeleteEntity subtype. Extension methods in
        // EntityTypeBuilderExtensions centralise: PK (id, ValueGeneratedNever),
        // DomainEvents ignore, xmin concurrency token, four audit columns + user
        // FKs (created_by, updated_by), and three soft-delete columns + deleted_by FK.
        builder
            .ConfigureBaseEntity()
            .ConfigureXminConcurrencyToken()
            .ConfigureAuditableEntity()
            .ConfigureSoftDeleteEntity();

        // ── Scalar Properties ─────────────────────────────────────────────────

        builder.Property(p => p.Name)
            .HasColumnName("name")
            .HasColumnType("varchar(255)")
            .IsRequired();

        builder.Property(p => p.Description)
            .HasColumnName("description")
            .HasColumnType("text");

        // ── Value Object: Sku → sku varchar(50) ──────────────────────────────
        // HasConversion maps the single string property to the sku column.
        // LINQ navigation p.Sku.Value cannot be used as an EF.Functions.Like
        // argument directly; search handlers use EF.Property<string>(p, "Sku")
        // instead.
        builder.Property(p => p.Sku)
            .HasConversion(
                s   => s.Value,
                val => Sku.Of(val))
            .HasColumnName("sku")
            .HasMaxLength(Sku.MaxLength)
            .IsRequired();

        // ── Value Object: Barcode? → barcode varchar(100) NULL ─────────────────
        // Nullable value objects cannot use ComplexProperty in EF Core 8 (no nullable
        // complex type support — tracking issue #31376, planned for EF Core 9).
        // HasConversion handles persistence; queries use equality comparison.
        builder.Property(p => p.Barcode)
            .HasConversion(
                b   => b != null ? b.Value : null,
                val => val != null ? Barcode.Of(val) : null)
            .HasColumnName("barcode")
            .HasColumnType("varchar(100)");

        // ── Value Object: Money → selling_price numeric(18,2) ─────────────────
        // NUMERIC(18,2) stores exact decimal values.  Floating-point types
        // (float/double) cannot represent monetary amounts precisely and must
        // never be used for money.
        builder.Property(p => p.Price)
            .HasConversion(
                m   => m.Amount,
                val => Money.Of(val))
            .HasColumnName("selling_price")
            .HasColumnType("numeric(18,2)")
            .IsRequired();

        // ── Value Object: Money? → purchase_price numeric(18,2) NULL ──────────
        builder.Property(p => p.CostPrice)
            .HasConversion(
                m   => m != null ? (decimal?)m.Amount : null,
                val => val.HasValue ? Money.Of(val.Value) : null)
            .HasColumnName("purchase_price")
            .HasColumnType("numeric(18,2)");

        // ── Stock ─────────────────────────────────────────────────────────────
        builder.Property(p => p.CurrentStock)
            .HasColumnName("current_stock")
            .IsRequired()
            .HasDefaultValue(0);

        // Domain field: LowStockThreshold — mapped to "minimum_stock" per DB design.
        builder.Property(p => p.LowStockThreshold)
            .HasColumnName("minimum_stock")
            .IsRequired()
            .HasDefaultValue(0);

        // ── Status (enum stored as VARCHAR) ────────────────────────────────────
        // Storing as string instead of int:
        //   - Migrations are safe when enum integer values change.
        //   - Database content is self-documenting.
        //   - CHECK constraint below ensures only valid values enter the column.
        builder.Property(p => p.Status)
            .HasColumnName("status")
            .HasColumnType("varchar(50)")
            .IsRequired()
            .HasConversion<string>();

        // ── FK scalar columns ─────────────────────────────────────────────────
        builder.Property(p => p.CategoryId)
            .HasColumnName("category_id")
            .IsRequired();

        builder.Property(p => p.SupplierId)
            .HasColumnName("supplier_id"); // nullable — domain model allows no supplier

        // ── Relationships ─────────────────────────────────────────────────────

        // Product → Category (RESTRICT: a product cannot exist without a category)
        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        // Product → Supplier (RESTRICT: supplier provenance preserved; optional FK)
        builder.HasOne<Supplier>()
            .WithMany()
            .HasForeignKey(p => p.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        // Product → ProductImage (CASCADE: images have no independent existence)
        // WithOne() omits the back-reference — ProductImage has no navigation to Product.
        builder.HasMany(p => p.Images)
            .WithOne()
            .HasForeignKey(pi => pi.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        // Instruct EF Core to use the private backing field _images when loading
        // the Images collection. The IReadOnlyCollection<ProductImage> wrapper is
        // a domain boundary guard — EF Core writes to the List<ProductImage> field
        // directly, bypassing the read-only wrapper.
        builder.Navigation(p => p.Images)
            .HasField("_images")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // ── Indexes ───────────────────────────────────────────────────────────

        // Partial unique: SKU unique only among active (non-deleted) products.
        builder.HasIndex(p => p.Sku)
            .HasDatabaseName("uix_products_sku_active")
            .HasFilter("is_deleted = false")
            .IsUnique();

        // Partial unique: barcode unique among active, non-null barcoded products.
        builder.HasIndex(p => p.Barcode)
            .HasDatabaseName("uix_products_barcode_active")
            .HasFilter("is_deleted = false AND barcode IS NOT NULL")
            .IsUnique();

        // B-Tree: category filter (most common product list query predicate)
        builder.HasIndex(p => p.CategoryId)
            .HasDatabaseName("ix_products_category_id");

        // B-Tree: supplier filter
        builder.HasIndex(p => p.SupplierId)
            .HasDatabaseName("ix_products_supplier_id");

        // Composite B-Tree: covers the most common list query (WHERE is_deleted = false AND status = ?)
        builder.HasIndex(p => new { p.IsDeleted, p.Status })
            .HasDatabaseName("ix_products_status_deleted");

        // Partial B-Tree: low-stock dashboard — avoids full scan by filtering
        // only active products and ordering by (current_stock, minimum_stock).
        builder.HasIndex(p => new { p.CurrentStock, p.LowStockThreshold })
            .HasDatabaseName("ix_products_low_stock")
            .HasFilter("is_deleted = false");

        // GIN trigram: enables LIKE '%term%' substring search on product names.
        // Requires the pg_trgm extension declared in ApplicationDbContext.OnModelCreating.
        // HasOperators("gin_trgm_ops") binds the GIN index to the trigram operator class.
        builder.HasIndex(p => p.Name)
            .HasDatabaseName("ix_products_name_trgm")
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops");
    }
}
