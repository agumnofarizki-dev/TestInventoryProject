using InventoryManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InventoryManagement.Persistence.Configurations;

/// <summary>
/// EF Core Fluent API mapping for ApplicationUser.
///
/// ──────────────────────────────────────────────────────────────────────────────
/// Scope: custom properties only
/// ──────────────────────────────────────────────────────────────────────────────
/// IdentityDbContext.OnModelCreating() already fully configures every property
/// that belongs to IdentityUser&lt;Guid&gt;:
///
///   Id, UserName, NormalizedUserName, Email, NormalizedEmail,
///   EmailConfirmed, PasswordHash, SecurityStamp, ConcurrencyStamp,
///   PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled,
///   LockoutEnd, LockoutEnabled, AccessFailedCount
///
/// It also registers:
///   - HasKey(u => u.Id)
///   - ConcurrencyStamp as a concurrency token
///   - Unique index on NormalizedUserName  (UserNameIndex)
///   - Non-unique index on NormalizedEmail (EmailIndex)
///   - ToTable("AspNetUsers")  ← overridden below to "users"
///
/// Re-configuring any of those here would duplicate logic and create subtle
/// ordering dependencies between this class and Identity's own registration.
/// This file configures only what IdentityUser does NOT know about.
///
/// ──────────────────────────────────────────────────────────────────────────────
/// Table name
/// ──────────────────────────────────────────────────────────────────────────────
/// The default "AspNetUsers" is overridden to "users" so the table fits the
/// project-wide snake_case naming convention used by every other business table.
/// This is a project-level naming policy, not a property-level configuration.
/// </summary>
public sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        // ── Table name ────────────────────────────────────────────────────────
        builder.ToTable("users");

        // ── Ignore non-persisted members ──────────────────────────────────────
        // EF Core has no knowledge of these two custom members.
        // Without Ignore() it would attempt to find database columns for them.

        // DomainEvents: in-memory collection dispatched post-SaveChanges.
        builder.Ignore(u => u.DomainEvents);

        // FullName: computed expression property (FirstName + " " + LastName).
        builder.Ignore(u => u.FullName);

        // ── Business properties ───────────────────────────────────────────────
        // These properties are added by ApplicationUser and are completely
        // unknown to IdentityUser<Guid>. Full configuration is required.

        builder.Property(u => u.FirstName)
            .HasColumnName("first_name")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(u => u.LastName)
            .HasColumnName("last_name")
            .HasMaxLength(100)
            .IsRequired();

        // Nullable: users without a profile image store NULL.
        builder.Property(u => u.ProfileImage)
            .HasColumnName("profile_image")
            .HasMaxLength(512);

        // Default true — every user is active at creation.
        builder.Property(u => u.IsActive)
            .HasColumnName("is_active")
            .IsRequired()
            .HasDefaultValue(true);

        // Nullable: NULL until the user first logs in.
        builder.Property(u => u.LastLoginAt)
            .HasColumnName("last_login_at")
            .HasColumnType("timestamp with time zone");

        // Nullable: NULL while the user is active.
        builder.Property(u => u.DeactivatedAt)
            .HasColumnName("deactivated_at")
            .HasColumnType("timestamp with time zone");

        // Nullable: NULL while active; SET NULL if the deactivating admin is removed.
        builder.Property(u => u.DeactivatedBy)
            .HasColumnName("deactivated_by");

        // ── Audit columns ─────────────────────────────────────────────────────
        // Standard audit trail, mirroring AuditableEntity but declared directly
        // because ApplicationUser cannot inherit AuditableEntity (IdentityUser
        // already owns the Id property and uses a different construction path).

        builder.Property(u => u.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        // Nullable: bootstrap seed admin has no prior creator; CreatedBy = own Id.
        builder.Property(u => u.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(u => u.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(u => u.UpdatedBy)
            .HasColumnName("updated_by");

        // ── RefreshTokens navigation ──────────────────────────────────────────
        // The HasOne/WithMany relationship is configured in RefreshTokenConfiguration
        // (dependent side). Only the backing-field access mode is set here so
        // EF Core uses the private _refreshTokens list rather than the public
        // IReadOnlyCollection wrapper (which has no setter).

        builder.Navigation(u => u.RefreshTokens)
            .HasField("_refreshTokens")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // ── Self-referential audit FKs ────────────────────────────────────────
        // All three are write-only scalar FKs — no navigation property.
        // They point back to users.id (the same table).

        // created_by → users.id ON DELETE RESTRICT
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(u => u.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);

        // updated_by → users.id ON DELETE RESTRICT
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(u => u.UpdatedBy)
            .OnDelete(DeleteBehavior.Restrict);

        // deactivated_by → users.id ON DELETE SET NULL
        // The deactivation fact (deactivated_at) is preserved if the actor is removed;
        // only the FK reference is nulled.
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(u => u.DeactivatedBy)
            .OnDelete(DeleteBehavior.SetNull);

        // ── Indexes ───────────────────────────────────────────────────────────
        // Identity registers: UserNameIndex (unique on NormalizedUserName) and
        // EmailIndex (non-unique on NormalizedEmail). These are preserved as-is.
        // The two indexes below are application-specific query optimizations.

        // Most user-list queries filter by IsActive — partial scans benefit from this.
        builder.HasIndex(u => u.IsActive)
            .HasDatabaseName("ix_users_is_active");

        // Administrative audit queries filter by DeactivatedAt date range.
        builder.HasIndex(u => u.DeactivatedAt)
            .HasDatabaseName("ix_users_deactivated_at");
    }
}

