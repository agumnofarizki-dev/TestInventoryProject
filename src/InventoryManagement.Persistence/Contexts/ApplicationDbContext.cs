using System.Reflection;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Persistence.Contexts;

/// <summary>
/// The single EF Core DbContext for the entire application.
///
/// Design decisions:
///
/// 1. sealed — no external subclassing; unit tests create it via
///    DbContextOptionsBuilder in-memory or via Testcontainers.
///
/// 2. Inherits IdentityDbContext&lt;ApplicationUser, ApplicationRole, Guid&gt; instead
///    of plain DbContext. This single change wires in all seven Identity tables
///    (users, roles, user_roles, user_claims, role_claims, user_logins,
///    user_tokens) and their Fluent API configurations automatically.
///    The generic parameters lock in our custom types and UUID primary keys.
///
/// 3. DbSets as expression-bodied properties backed by Set&lt;T&gt;() — avoids
///    the null-initialization ceremony of auto-properties and still gives
///    callers a typed query entry point. The Users / Roles DbSets are already
///    exposed by IdentityDbContext; only application-specific sets are listed.
///
/// 4. ApplyConfigurationsFromAssembly() — all Fluent API mapping lives in
///    dedicated IEntityTypeConfiguration&lt;T&gt; classes under /Configurations.
///    OnModelCreating stays clean regardless of how many entities are added.
///    ApplicationUserConfiguration and ApplicationRoleConfiguration rename
///    Identity's default "AspNetXxx" tables to snake_case equivalents.
///
/// 5. HasPostgresExtension("pg_trgm") — declares the trigram extension that
///    the GIN index on products.name requires. EF Core migrations will emit
///    CREATE EXTENSION IF NOT EXISTS pg_trgm automatically.
///
/// 6. Soft delete — global query filters (HasQueryFilter) are registered inside
///    each entity's IEntityTypeConfiguration&lt;T&gt;, not here, so they live next
///    to the entity mapping they belong to.
///
/// 7. Audit fields — populated by AuditSaveChangesInterceptor, registered via
///    AddSaveChangesInterceptor() in the DI extension.
///
/// 8. Optimistic concurrency — xmin shadow-property pattern for custom aggregates
///    (Category, Supplier, Product). ApplicationUser uses ConcurrencyStamp
///    managed by UserManager.
/// </summary>
public sealed class ApplicationDbContext
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>, IApplicationDbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    // ── DbSets ────────────────────────────────────────────────────────────────
    // Note: Users (DbSet<ApplicationUser>) and Roles (DbSet<ApplicationRole>)
    // are already exposed by IdentityDbContext — no need to redeclare them.

    /// <summary>JWT refresh tokens. Owned by ApplicationUser aggregate; cascade-deleted with owner.</summary>
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    /// <summary>Product categories. Soft-deleted.</summary>
    public DbSet<Category> Categories => Set<Category>();

    /// <summary>Product suppliers. Soft-deleted.</summary>
    public DbSet<Supplier> Suppliers => Set<Supplier>();

    /// <summary>Products — the central catalog aggregate. Soft-deleted.</summary>
    public DbSet<Product> Products => Set<Product>();

    /// <summary>Product images. Cascade-deleted with their owning product.</summary>
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();

    /// <summary>Immutable stock movement ledger. Append-only; never deleted.</summary>
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();

    /// <summary>Immutable compliance audit trail. Append-only; never deleted.</summary>
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // ── Raw-SQL search helpers (IApplicationDbContext) ────────────────────────

    /// <inheritdoc/>
    public IQueryable<Product> RawSearchProducts(FormattableString sql) =>
        Products.FromSqlInterpolated(sql).IgnoreQueryFilters().AsNoTracking();

    /// <inheritdoc/>
    public IQueryable<Supplier> RawSearchSuppliers(FormattableString sql) =>
        Suppliers.FromSqlInterpolated(sql).IgnoreQueryFilters().AsNoTracking();

    /// <inheritdoc/>
    public void ClearChangeTracker() => ChangeTracker.Clear();

    // ── Model configuration ───────────────────────────────────────────────────

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // IMPORTANT: base.OnModelCreating must be called first.
        // IdentityDbContext.OnModelCreating configures all seven Identity tables
        // with their relationships, indexes, and column defaults. Our configurations
        // run after this call via ApplyConfigurationsFromAssembly and selectively
        // override column names and add application-specific mappings.
        base.OnModelCreating(modelBuilder);

        // Declare the pg_trgm extension. EF Core migrations will emit:
        //   CREATE EXTENSION IF NOT EXISTS pg_trgm;
        // Required by the GIN trigram index on products.name for LIKE '%…%' search.
        modelBuilder.HasPostgresExtension("pg_trgm");

        // ── Identity table renames → snake_case ───────────────────────────────
        // Identity defaults to "AspNetXxx" names. All seven tables are renamed
        // to fit the project-wide snake_case convention used by every business table.
        //
        // ApplicationUser → "users"  is handled by ApplicationUserConfiguration.
        // ApplicationRole → "roles"  is renamed here because ApplicationRole has
        //   no custom properties and therefore needs no IEntityTypeConfiguration class.
        // The five supporting / join tables below also have no custom properties.

        modelBuilder.Entity<ApplicationRole>().ToTable("roles");
        modelBuilder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        modelBuilder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        modelBuilder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        modelBuilder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
        modelBuilder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");

        // Discover and apply every IEntityTypeConfiguration<T> in this assembly.
        // Runs after base.OnModelCreating so our overrides take precedence.
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }

    // ── SaveChanges ───────────────────────────────────────────────────────────
    // Both overrides delegate entirely to base. Cross-cutting persistence concerns
    // are handled by registered interceptors (ISaveChangesInterceptor) so they
    // remain independently testable and do not bloat this class:
    //
    //   AuditSaveChangesInterceptor
    //     — sets CreatedAt / CreatedBy on Added entities
    //     — sets UpdatedAt / UpdatedBy on Modified entities
    //
    //   SoftDeleteSaveChangesInterceptor
    //     — converts EntityState.Deleted → EntityState.Modified + IsDeleted = true
    //       for SoftDeleteEntity subtypes before the SQL is generated

    public override Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default)
        => base.SaveChangesAsync(cancellationToken);

    public override int SaveChanges()
        => base.SaveChanges();
}
