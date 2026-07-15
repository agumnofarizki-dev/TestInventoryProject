using InventoryManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace InventoryManagement.Application.Interfaces;

/// <summary>
/// Exposes the EF Core <see cref="DbSet{TEntity}"/> collections required by
/// Application-layer query handlers and specifications, without coupling them
/// to the concrete <c>ApplicationDbContext</c> in the Persistence project.
///
/// <para>
/// Only Application-layer code (query handlers, specifications) should depend
/// on this interface. Command handlers that mutate state should go through
/// <see cref="IUnitOfWork"/> and the typed repository contracts so that the
/// transaction boundary remains explicit.
/// </para>
///
/// <para>
/// Identity sets (<c>Users</c>, <c>Roles</c>) are included so that handlers
/// that need to resolve a user by ID or validate roles can do so through the
/// same abstraction rather than injecting both this interface and
/// <c>UserManager&lt;ApplicationUser&gt;</c>.
/// </para>
/// </summary>
public interface IApplicationDbContext
{
    // ── Identity ──────────────────────────────────────────────────────────────

    DbSet<ApplicationUser> Users { get; }
    DbSet<ApplicationRole> Roles { get; }
    DbSet<RefreshToken> RefreshTokens { get; }

    // ── Catalogue ────────────────────────────────────────────────────────────

    DbSet<Product> Products { get; }
    DbSet<ProductImage> ProductImages { get; }
    DbSet<Category> Categories { get; }
    DbSet<Supplier> Suppliers { get; }

    // ── Inventory ────────────────────────────────────────────────────────────

    DbSet<InventoryTransaction> InventoryTransactions { get; }

    // ── Audit ─────────────────────────────────────────────────────────────────

    DbSet<AuditLog> AuditLogs { get; }

    // ── Infrastructure ───────────────────────────────────────────────────────

    /// <summary>
    /// Provides access to EF Core database operations (e.g., <c>BeginTransactionAsync</c>).
    /// Exposed to allow handlers to manage explicit transactions when required.
    /// </summary>
    DatabaseFacade Database { get; }

    /// <summary>Persists all pending changes in the current unit of work.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    // ── Raw-SQL search helpers ────────────────────────────────────────────────
    // FromSqlInterpolated lives in Microsoft.EntityFrameworkCore.Relational
    // (not available in the Application project).  These methods delegate the
    // raw-SQL call to the Persistence layer while keeping the Application layer
    // free of relational-package dependencies.  The FormattableString
    // interpolated parameters are treated as bind parameters by the Persistence
    // implementation — safe from SQL injection.

    /// <summary>
    /// Returns a composable, no-tracking <see cref="IQueryable{Product}"/>
    /// whose WHERE clause is supplied as a parameterised raw-SQL
    /// <see cref="FormattableString"/> (e.g. a LIKE predicate over
    /// <c>name</c>, <c>sku</c>, and <c>barcode</c>).
    /// </summary>
    IQueryable<Product> RawSearchProducts(FormattableString sql);

    /// <summary>
    /// Returns a composable, no-tracking <see cref="IQueryable{Supplier}"/>
    /// whose WHERE clause is supplied as a parameterised raw-SQL
    /// <see cref="FormattableString"/> (e.g. a LIKE predicate over
    /// <c>name</c>, <c>email</c>, and <c>phone</c>).
    /// </summary>
    IQueryable<Supplier> RawSearchSuppliers(FormattableString sql);

    /// <summary>
    /// Detaches all tracked entities, allowing handlers to reload them
    /// fresh from the database on the next query (e.g. after a
    /// <see cref="Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException"/> retry).
    /// </summary>
    void ClearChangeTracker();
}
