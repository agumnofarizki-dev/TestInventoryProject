using System.Text.Json;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InventoryManagement.Persistence.Configurations;

/// <summary>
/// Fluent API mapping for the Supplier aggregate root.
///
/// Conventions match ProductConfiguration and CategoryConfiguration exactly:
///   - snake_case column names.
///   - Soft delete + audit fields from base classes.
///   - Write-only User FK references (no navigation properties).
///   - Optimistic concurrency via PostgreSQL xmin shadow property.
///   - DomainEvents ignored.
///
/// Value object notes:
///   Email and PhoneNumber wrap a single scalar → HasConversion to varchar.
///   Address wraps five optional strings. The database design collapses the
///   entire address into a single TEXT column, so the value object is round-
///   tripped through JSON via a private DTO record.
///
///   ContactPerson and Notes are plain nullable strings present in the domain
///   model but absent from the original DB design table specification. They
///   are mapped as additional nullable columns that migrations will create.
/// </summary>
public sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    // Private DTO used exclusively for Address JSON serialisation.
    // A nested record keeps this concern fully contained inside the
    // configuration class — no leakage into domain or application layers.
    private sealed record AddressJson(
        string  Street,
        string? City,
        string? State,
        string? PostalCode,
        string? Country);

    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        // ── Table ─────────────────────────────────────────────────────────────
        builder.ToTable("suppliers");

        // ── Common base-class configuration ───────────────────────────────────
        builder
            .ConfigureBaseEntity()
            .ConfigureXminConcurrencyToken()
            .ConfigureAuditableEntity()
            .ConfigureSoftDeleteEntity();

        // ── Scalar Properties ─────────────────────────────────────────────────

        builder.Property(s => s.Name)
            .HasColumnName("name")
            .HasColumnType("varchar(255)")
            .IsRequired();

        // ── Value Object: Email → email varchar(254) NOT NULL ─────────────────
        // Email is normalised to lowercase in Email.Of(), so the stored value is
        // always lowercase — consistent with the unique index.
        // HasConversion maps to the email column; LIKE queries use
        // EF.Property<string>(s, "Email") to access the underlying string.
        builder.Property(s => s.Email)
            .HasConversion(
                e   => e.Value,
                val => Email.Of(val))
            .HasColumnName("email")
            .HasColumnType("varchar(254)")
            .IsRequired();

        // ── Value Object: PhoneNumber? → phone varchar(50) NULL ──────────────
        // Nullable — kept as HasConversion (ComplexProperty does not support null
        // complex types in EF Core 8).  Queries use equality comparison.
        builder.Property(s => s.Phone)
            .HasConversion(
                p   => p != null ? p.Value : null,
                val => val != null ? PhoneNumber.Of(val) : null)
            .HasColumnName("phone")
            .HasColumnType("varchar(50)");

        // ── Value Object: Address? → address TEXT NULL ─────────────────────────
        // The DB design stores the full address as a single TEXT column.
        // JSON is used for the round-trip so all five address fields
        // (Street, City, State, PostalCode, Country) survive persist/load
        // without loss. A private DTO record is used to avoid relying on
        // System.Text.Json's anonymous-type deserialisation.
        builder.Property(s => s.Address)
            .HasConversion(
                address => address == null
                    ? null
                    : JsonSerializer.Serialize(
                        new AddressJson(
                            address.Street,
                            address.City,
                            address.State,
                            address.PostalCode,
                            address.Country),
                        (JsonSerializerOptions?)null),
                json => json == null
                    ? null
                    : DeserializeAddress(json))
            .HasColumnName("address")
            .HasColumnType("text");

        // ── ContactPerson — varchar(255) NULL ──────────────────────────────────
        // Present in the domain model; added as an additional nullable column.
        builder.Property(s => s.ContactPerson)
            .HasColumnName("contact_person")
            .HasColumnType("varchar(255)");

        // ── Notes — TEXT NULL ──────────────────────────────────────────────────
        builder.Property(s => s.Notes)
            .HasColumnName("notes")
            .HasColumnType("text");

        // ── Indexes ───────────────────────────────────────────────────────────

        // Partial unique: email unique only among active (non-deleted) suppliers.
        builder.HasIndex(s => s.Email)
            .HasDatabaseName("uix_suppliers_email_active")
            .HasFilter("is_deleted = false")
            .IsUnique();

        // B-Tree: supplier name search and sort.
        builder.HasIndex(s => s.Name)
            .HasDatabaseName("ix_suppliers_name");
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    private static Address? DeserializeAddress(string json)
    {
        var dto = JsonSerializer.Deserialize<AddressJson>(json);
        return dto is null
            ? null
            : Address.Of(dto.Street, dto.City, dto.State, dto.PostalCode, dto.Country);
    }
}
