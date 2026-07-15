using InventoryManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InventoryManagement.Persistence.Configurations;

/// <summary>
/// Fluent API mapping for the ProductImage entity.
///
/// ProductImage is a child entity of the Product aggregate. It has no independent
/// existence — its lifetime is owned by the product. Rows are hard-deleted via
/// CASCADE when the parent Product is hard-deleted (which only happens in tests
/// or migrations; in production, Products are soft-deleted and their images remain).
///
/// Key design decisions:
///   - No soft-delete: images are managed as a collection via Product.Images.
///   - image_url capped at 512 chars (ample for full-length CDN URLs).
///   - alt_text capped at 255 chars (standard for HTML alt attributes).
///   - Partial unique index ensures at most one primary image per product.
///   - Composite index on (product_id, display_order) covers the ordered image
///     list query without a sort-after-fetch.
///
/// The HasMany/WithOne FK relationship is configured in ProductConfiguration
/// (principal side) where the named navigation property Images lives.
/// This file configures only the dependent side: table, columns, and indexes.
/// </summary>
public sealed class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> builder)
    {
        builder.ToTable("product_images");

        // ── Common BaseEntity plumbing ─────────────────────────────────────────
        // Configures: PK (id, ValueGeneratedNever), Ignore(DomainEvents).
        builder.ConfigureBaseEntity();

        // ── FK column ─────────────────────────────────────────────────────────

        builder.Property(pi => pi.ProductId)
            .HasColumnName("product_id")
            .IsRequired();

        // ── Scalar columns ────────────────────────────────────────────────────

        // 512 chars accommodates long CDN URLs including query-string signing tokens.
        builder.Property(pi => pi.ImageUrl)
            .HasColumnName("image_url")
            .HasMaxLength(512)
            .IsRequired();

        // HTML alt text — 255 chars is the widely accepted practical maximum.
        builder.Property(pi => pi.AltText)
            .HasColumnName("alt_text")
            .HasMaxLength(255);

        builder.Property(pi => pi.IsPrimary)
            .HasColumnName("is_primary")
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(pi => pi.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        // ── Indexes ───────────────────────────────────────────────────────────

        // Ordered image list for a product — covers the common "load gallery" query.
        builder.HasIndex(pi => new { pi.ProductId, pi.DisplayOrder })
            .HasDatabaseName("ix_product_images_product_order");

        // Partial unique: at most one primary image per product.
        // Only rows with is_primary = true are included, keeping the index tiny.
        builder.HasIndex(pi => new { pi.ProductId, pi.IsPrimary })
            .HasDatabaseName("uix_product_images_primary")
            .HasFilter("is_primary = true")
            .IsUnique();
    }
}
