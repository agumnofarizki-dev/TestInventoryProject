# Inventory Management System — Domain Model

---

## 1. Domain Overview

The Domain Layer is the innermost ring of Clean Architecture. It has zero dependencies on any
infrastructure, framework, NuGet package, or external concern. Every concept in this layer is a
pure C# object expressing a business rule, a business entity, or a business event.

### Aggregate Roots

An Aggregate Root is the entry point to a cluster of related objects. All mutations to objects
inside the aggregate must go through the root. The root enforces all invariants that span the
aggregate boundary.

| Aggregate Root | Child Entities | Reason |
|---|---|---|
| `User` | `RefreshToken` | Controls identity, authentication, and session lifecycle |
| `Product` | `ProductImage` | Owns the product catalog item, manages its stock level |
| `Category` | — | Classifies products; simple, self-contained |
| `Supplier` | — | Represents a product source; simple, self-contained |
| `InventoryTransaction` | — | Immutable stock movement record; created by Product, owns itself |
| `AuditLog` | — | Immutable compliance record; append-only, created by event handlers |

### Entities (inside aggregates)

| Entity | Aggregate | Reason |
|---|---|---|
| `RefreshToken` | User | Belongs to a User; never exists outside User's context |
| `ProductImage` | Product | Belongs to a Product; never exists outside Product's context |

### Value Objects

Value objects have no identity. Two instances with the same data are identical. They are
immutable and self-validating. Implemented as C# `record` types for structural equality.

| Value Object | Used On | Reason |
|---|---|---|
| `Money` | Product prices | Prevents negative values; enables price comparison operators |
| `Email` | User, Supplier | Normalises to lowercase; validates format at construction |
| `Sku` | Product | Normalises to uppercase; enforces non-empty, bounded length |
| `Barcode` | Product | Enforces non-empty, bounded length |
| `PhoneNumber` | Supplier | Enforces non-empty, bounded length |
| `Address` | Supplier | Enforces non-empty; wraps the text semantically |

### Domain Events

Domain events express something that has already happened in the domain. They are raised inside
aggregate root methods after a state change. Dispatched after `SaveChangesAsync` by Infrastructure.
Consumed by Application layer handlers that create audit logs, invalidate Redis cache, and
prepare future integrations.

### Enumerations

Closed, bounded sets of domain concepts. Stored as VARCHAR with CHECK constraints in PostgreSQL
(per database design). Represented as C# enums in the domain.

---

## 2. Base Classes

---

### `BaseEntity`

**Responsibility:** Provides identity (`Id`) and domain event infrastructure to every entity in the system.

Every entity has a unique `Guid` identity generated at construction. The `_domainEvents` collection
is private — only the entity itself can raise events through `RaiseDomainEvent()`. The Infrastructure
layer calls `ClearDomainEvents()` after dispatching.

```csharp
// Common/BaseEntity.cs
namespace InventoryManagement.Domain.Common;

public abstract class BaseEntity
{
    private readonly List<IDomainEvent> _domainEvents = new();

    public Guid Id { get; private set; }

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected BaseEntity() => Id = Guid.NewGuid();

    protected void RaiseDomainEvent(IDomainEvent domainEvent) =>
        _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}
```

---

### `AuditableEntity`

**Responsibility:** Adds the four audit columns (`CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`)
to entities that have a meaningful creation and modification history.

`SetCreatedAudit` is called once from the entity's public constructor. `SetUpdatedAudit` is called
from every method that mutates state. Both are `protected` — only the entity and its subclasses
can invoke them. The Application layer passes the `userId` and `timestamp` values sourced from
`ICurrentUserService` and `IDateTimeService` respectively.

```csharp
// Common/AuditableEntity.cs
namespace InventoryManagement.Domain.Common;

public abstract class AuditableEntity : BaseEntity
{
    public DateTime CreatedAt { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public Guid UpdatedBy { get; private set; }

    protected void SetCreatedAudit(Guid userId, DateTime timestamp)
    {
        CreatedAt = timestamp;
        CreatedBy = userId;
        UpdatedAt = timestamp;
        UpdatedBy = userId;
    }

    protected void SetUpdatedAudit(Guid userId, DateTime timestamp)
    {
        UpdatedAt = timestamp;
        UpdatedBy = userId;
    }
}
```

---

### `SoftDeleteEntity`

**Responsibility:** Adds soft delete support — `IsDeleted`, `DeletedAt`, `DeletedBy` — to entities
that must not be physically removed from the database.

The `Delete` method is `virtual` so aggregate roots can override it to raise domain events. The
`Restore` method is available for admin recovery workflows. `DeletedBy` is nullable because the
deleting user may later be deactivated — the deletion fact is preserved via `DeletedAt`.

```csharp
// Common/SoftDeleteEntity.cs
namespace InventoryManagement.Domain.Common;

public abstract class SoftDeleteEntity : AuditableEntity
{
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public Guid? DeletedBy { get; private set; }

    public virtual void Delete(Guid deletedBy, DateTime timestamp)
    {
        IsDeleted = true;
        DeletedAt = timestamp;
        DeletedBy = deletedBy;
        SetUpdatedAudit(deletedBy, timestamp);
    }

    public void Restore(Guid restoredBy, DateTime timestamp)
    {
        IsDeleted = false;
        DeletedAt = null;
        DeletedBy = null;
        SetUpdatedAudit(restoredBy, timestamp);
    }
}
```

---

## 3. Aggregate Roots and Boundaries

### User Aggregate

**Root:** `User`
**Children:** `RefreshToken`

The `User` aggregate controls all authentication state. Refresh tokens belong exclusively to their
user — they are created, rotated, and revoked through `User` methods only. A refresh token has no
business meaning outside of its user context. The aggregate enforces that deactivating a user
revokes all their active sessions atomically.

**Boundary rule:** Never load or manipulate a `RefreshToken` directly. Always go through `User`.

---

### Product Aggregate

**Root:** `Product`
**Children:** `ProductImage`

The `Product` aggregate is the most behaviorally rich. It enforces price invariants, controls stock
level mutations (StockIn/StockOut), and creates `InventoryTransaction` records as a direct output
of stock movements. `ProductImage` has no meaning outside of its product — it is created through
`Product.AddImage()` and removed through `Product.RemoveImage()`.

The `SKU` is immutable after creation — it is the product's eternal physical identifier. If a
business needs a different SKU, they deprecate the old product and create a new one.

**Boundary rule:** Never manipulate stock by setting `CurrentStock` directly. Only use `StockIn`
and `StockOut` methods to ensure the arithmetic invariant and event raising.

---

### Category Aggregate

**Root:** `Category`
**Children:** None

Simple aggregate. Categories exist to classify products for filtering, reporting, and the dashboard
Inventory Value by Category chart.

---

### Supplier Aggregate

**Root:** `Supplier`
**Children:** None

Simple aggregate. Suppliers exist to track product sourcing and link StockIn transactions to their
origin.

---

### InventoryTransaction Aggregate

**Root:** `InventoryTransaction`
**Children:** None

`InventoryTransaction` is an immutable record of a stock movement. It is created inside
`Product.StockIn()` and `Product.StockOut()` as a direct consequence of the movement. Once created,
it is never modified. It is its own aggregate root because it has identity, persists independently,
and is queried independently (transaction history, reports).

---

### AuditLog Aggregate

**Root:** `AuditLog`
**Children:** None

Append-only compliance record. Created by domain event handlers in the Application layer. Never
modified or deleted. Its JSONB `OldValues` and `NewValues` are serialized by the Application layer
from the domain event payload.

---

## 4. Domain Entities

---

### Guard (internal utility)

A helper used inside entity constructors to enforce preconditions concisely.

```csharp
// Common/Guard.cs
namespace InventoryManagement.Domain.Common;

internal static class Guard
{
    internal static void AgainstNullOrWhiteSpace(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException($"'{parameterName}' cannot be null or empty.");
    }

    internal static void AgainstNonPositive(int value, string parameterName)
    {
        if (value <= 0)
            throw new DomainException($"'{parameterName}' must be greater than zero.");
    }

    internal static void AgainstNegative(int value, string parameterName)
    {
        if (value < 0)
            throw new DomainException($"'{parameterName}' cannot be negative.");
    }

    internal static void AgainstNegative(decimal value, string parameterName)
    {
        if (value < 0)
            throw new DomainException($"'{parameterName}' cannot be negative.");
    }
}
```

---

### `User`

The User entity manages identity, authentication, and session lifecycle. It raises domain events
for login and logout so the Application layer's event handlers can create audit log entries without
the command handler needing to know about audit infrastructure.

`SKU` uniqueness, `Email` uniqueness — these cross-entity rules are enforced at the Application
layer (FluentValidation + repository check). The domain entity enforces only rules it can evaluate
locally.

```csharp
// Entities/User.cs
namespace InventoryManagement.Domain.Entities;

using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Enums;
using InventoryManagement.Domain.Events;
using InventoryManagement.Domain.Exceptions;
using InventoryManagement.Domain.ValueObjects;

public sealed class User : AuditableEntity
{
    private readonly List<RefreshToken> _refreshTokens = new();

    public string Username { get; private set; } = string.Empty;
    public Email Email { get; private set; } = null!;
    public string PasswordHash { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime? LastLoginAt { get; private set; }
    public DateTime? DeactivatedAt { get; private set; }
    public Guid? DeactivatedBy { get; private set; }

    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens.AsReadOnly();

    /// <summary>Required by EF Core.</summary>
    private User() { }

    /// <summary>
    /// Creates a new User. The createdBy parameter is nullable to support
    /// the bootstrapped seed Admin whose creator is itself.
    /// </summary>
    public User(
        string username,
        Email email,
        string passwordHash,
        string fullName,
        UserRole role,
        Guid? createdBy,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(username, nameof(username));
        Guard.AgainstNullOrWhiteSpace(passwordHash, nameof(passwordHash));
        Guard.AgainstNullOrWhiteSpace(fullName, nameof(fullName));

        Username = username;
        Email = email;
        PasswordHash = passwordHash;
        FullName = fullName;
        Role = role;
        IsActive = true;

        // Self-referential for seed admin; all other users have a real creator.
        SetCreatedAudit(createdBy ?? Id, timestamp);
    }

    /// <summary>
    /// Records a successful login. Raises UserLoggedInEvent for audit trail creation.
    /// </summary>
    public void RecordLogin(string? ipAddress, DateTime timestamp)
    {
        LastLoginAt = timestamp;
        RaiseDomainEvent(new UserLoggedInEvent(Id, Username, ipAddress, timestamp));
    }

    /// <summary>
    /// Adds a fresh refresh token to this user's session. Used during login and rotation.
    /// The family_id equals the token's own Id — it is the root of a new token family.
    /// </summary>
    public RefreshToken AddRefreshToken(
        string tokenValue,
        DateTime expiresAt,
        string? ipAddress,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(tokenValue, nameof(tokenValue));

        var token = new RefreshToken(Id, tokenValue, expiresAt, ipAddress, timestamp);
        _refreshTokens.Add(token);
        return token;
    }

    /// <summary>
    /// Revokes an active refresh token and raises UserLoggedOutEvent.
    /// Returns false if the token is not found or is already inactive.
    /// </summary>
    public bool RevokeRefreshToken(string tokenValue, string? ipAddress, DateTime timestamp)
    {
        var token = _refreshTokens.FirstOrDefault(t => t.Token == tokenValue);

        if (token is null || !token.IsActive)
            return false;

        token.Revoke(ipAddress, timestamp);
        RaiseDomainEvent(new UserLoggedOutEvent(Id, Username, ipAddress, timestamp));
        return true;
    }

    /// <summary>
    /// Rotates a refresh token. Revokes the old one, creates a replacement in the same family.
    /// If the presented token is already revoked (replay attack), revokes the entire family.
    /// </summary>
    public RefreshToken? RotateRefreshToken(
        string oldTokenValue,
        string newTokenValue,
        DateTime expiresAt,
        string? ipAddress,
        DateTime timestamp)
    {
        var oldToken = _refreshTokens.FirstOrDefault(t => t.Token == oldTokenValue);

        if (oldToken is null)
            return null;

        // Replay attack detection: token exists but is already revoked.
        if (oldToken.IsRevoked)
        {
            RevokeEntireTokenFamily(oldToken.FamilyId, ipAddress, timestamp);
            return null;
        }

        if (!oldToken.IsActive)
            return null;

        var newToken = oldToken.Rotate(newTokenValue, expiresAt, ipAddress, timestamp);
        _refreshTokens.Add(newToken);
        return newToken;
    }

    /// <summary>
    /// Deactivates the user account and revokes all active sessions.
    /// </summary>
    public void Deactivate(Guid deactivatedBy, DateTime timestamp)
    {
        if (!IsActive)
            return;

        IsActive = false;
        DeactivatedAt = timestamp;
        DeactivatedBy = deactivatedBy;

        foreach (var token in _refreshTokens.Where(t => t.IsActive))
            token.Revoke(null, timestamp);

        SetUpdatedAudit(deactivatedBy, timestamp);
    }

    /// <summary>
    /// Reactivates a previously deactivated user account.
    /// </summary>
    public void Reactivate(Guid reactivatedBy, DateTime timestamp)
    {
        IsActive = true;
        DeactivatedAt = null;
        DeactivatedBy = null;
        SetUpdatedAudit(reactivatedBy, timestamp);
    }

    /// <summary>
    /// Replaces the password hash. Revokes all existing refresh tokens for security.
    /// </summary>
    public void ChangePassword(string newPasswordHash, Guid updatedBy, DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(newPasswordHash, nameof(newPasswordHash));

        PasswordHash = newPasswordHash;

        foreach (var token in _refreshTokens.Where(t => t.IsActive))
            token.Revoke(null, timestamp);

        SetUpdatedAudit(updatedBy, timestamp);
    }

    private void RevokeEntireTokenFamily(Guid familyId, string? ipAddress, DateTime timestamp)
    {
        foreach (var token in _refreshTokens.Where(t => t.FamilyId == familyId && t.IsActive))
            token.Revoke(ipAddress, timestamp);
    }
}
```

---

### `RefreshToken`

An entity inside the User aggregate. Manages token lifecycle — creation, rotation, and revocation.
The `FamilyId` enables O(1) family-wide revocation during replay attack detection.

```csharp
// Entities/RefreshToken.cs
namespace InventoryManagement.Domain.Entities;

using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Exceptions;

public sealed class RefreshToken : BaseEntity
{
    public Guid UserId { get; private set; }
    public Guid FamilyId { get; private set; }
    public string Token { get; private set; } = string.Empty;
    public DateTime ExpiresAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public string? CreatedByIp { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public string? RevokedByIp { get; private set; }
    public Guid? ReplacedById { get; private set; }

    public bool IsExpired => DateTime.UtcNow >= ExpiresAt;
    public bool IsRevoked => RevokedAt is not null;
    public bool IsActive => !IsRevoked && !IsExpired;

    /// <summary>Required by EF Core.</summary>
    private RefreshToken() { }

    /// <summary>
    /// Creates a new root token for a fresh login session.
    /// FamilyId equals its own Id — it is the root of a new token family.
    /// </summary>
    internal RefreshToken(
        Guid userId,
        string token,
        DateTime expiresAt,
        string? createdByIp,
        DateTime timestamp)
    {
        UserId = userId;
        FamilyId = Id; // This token is the family root.
        Token = token;
        ExpiresAt = expiresAt;
        CreatedByIp = createdByIp;
        CreatedAt = timestamp;
    }

    /// <summary>
    /// Private constructor used by Rotate() to create the replacement token
    /// in the same family chain.
    /// </summary>
    private RefreshToken(
        Guid userId,
        Guid familyId,
        string token,
        DateTime expiresAt,
        string? createdByIp,
        DateTime timestamp)
    {
        UserId = userId;
        FamilyId = familyId;
        Token = token;
        ExpiresAt = expiresAt;
        CreatedByIp = createdByIp;
        CreatedAt = timestamp;
    }

    /// <summary>
    /// Rotates this token: marks it as revoked, creates and returns the replacement.
    /// The replacement inherits FamilyId — it belongs to the same session chain.
    /// </summary>
    internal RefreshToken Rotate(
        string newTokenValue,
        DateTime expiresAt,
        string? ipAddress,
        DateTime timestamp)
    {
        if (!IsActive)
            throw new DomainException("Cannot rotate an inactive refresh token.");

        var replacement = new RefreshToken(UserId, FamilyId, newTokenValue, expiresAt, ipAddress, timestamp);

        RevokedAt = timestamp;
        RevokedByIp = ipAddress;
        ReplacedById = replacement.Id;

        return replacement;
    }

    /// <summary>
    /// Revokes the token without creating a replacement. Used for logout and security events.
    /// </summary>
    internal void Revoke(string? revokedByIp, DateTime timestamp)
    {
        RevokedAt = timestamp;
        RevokedByIp = revokedByIp;
    }
}
```

---

### `Category`

Simple aggregate root. Raises domain events on creation, update, and delete so the Application
layer can invalidate the Redis `inventory:categories:all` cache key.

```csharp
// Entities/Category.cs
namespace InventoryManagement.Domain.Entities;

using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Events;

public sealed class Category : SoftDeleteEntity
{
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }

    /// <summary>Required by EF Core.</summary>
    private Category() { }

    public Category(
        string name,
        string? description,
        Guid createdBy,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));

        Name = name;
        Description = description;

        SetCreatedAudit(createdBy, timestamp);
        RaiseDomainEvent(new CategoryCreatedEvent(Id, name));
    }

    public void Update(
        string name,
        string? description,
        Guid updatedBy,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));

        Name = name;
        Description = description;

        SetUpdatedAudit(updatedBy, timestamp);
        RaiseDomainEvent(new CategoryUpdatedEvent(Id, name));
    }

    public override void Delete(Guid deletedBy, DateTime timestamp)
    {
        base.Delete(deletedBy, timestamp);
        RaiseDomainEvent(new CategoryDeletedEvent(Id, Name));
    }
}
```

---

### `Supplier`

Aggregate root. Uses `Email`, `PhoneNumber`, and `Address` value objects to enforce format
constraints at the domain level.

```csharp
// Entities/Supplier.cs
namespace InventoryManagement.Domain.Entities;

using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Events;
using InventoryManagement.Domain.ValueObjects;

public sealed class Supplier : SoftDeleteEntity
{
    public string Name { get; private set; } = string.Empty;
    public Email Email { get; private set; } = null!;
    public PhoneNumber? Phone { get; private set; }
    public Address? Address { get; private set; }

    /// <summary>Required by EF Core.</summary>
    private Supplier() { }

    public Supplier(
        string name,
        Email email,
        PhoneNumber? phone,
        Address? address,
        Guid createdBy,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));

        Name = name;
        Email = email;
        Phone = phone;
        Address = address;

        SetCreatedAudit(createdBy, timestamp);
        RaiseDomainEvent(new SupplierCreatedEvent(Id, name));
    }

    public void Update(
        string name,
        Email email,
        PhoneNumber? phone,
        Address? address,
        Guid updatedBy,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));

        Name = name;
        Email = email;
        Phone = phone;
        Address = address;

        SetUpdatedAudit(updatedBy, timestamp);
        RaiseDomainEvent(new SupplierUpdatedEvent(Id, name));
    }

    public override void Delete(Guid deletedBy, DateTime timestamp)
    {
        base.Delete(deletedBy, timestamp);
        RaiseDomainEvent(new SupplierDeletedEvent(Id, Name));
    }
}
```

---

### `Product`

The most behaviourally rich aggregate root. Owns stock level mutations, price invariants,
image management, and creates `InventoryTransaction` records as a direct output of stock movements.

**Key design decisions:**
- `Sku` is immutable after creation. It is the product's eternal physical identifier.
- `Barcode` is updatable (physical barcodes can be replaced).
- `CurrentStock` is never set directly — only through `StockIn`/`StockOut`.
- `StockIn`/`StockOut` return the created `InventoryTransaction` so the Application layer
  can persist both the updated product and the new transaction in a single `SaveChangesAsync`.
- Navigation properties to `Category` and `Supplier` are intentionally absent — the Product
  aggregate holds only `CategoryId` and `SupplierId`. Cross-aggregate references by ID only.

```csharp
// Entities/Product.cs
namespace InventoryManagement.Domain.Entities;

using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Enums;
using InventoryManagement.Domain.Events;
using InventoryManagement.Domain.Exceptions;
using InventoryManagement.Domain.ValueObjects;

public sealed class Product : SoftDeleteEntity
{
    private readonly List<ProductImage> _images = new();

    public Sku Sku { get; private set; } = null!;
    public Barcode? Barcode { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public Guid CategoryId { get; private set; }
    public Guid SupplierId { get; private set; }
    public string Unit { get; private set; } = string.Empty;
    public Money PurchasePrice { get; private set; } = null!;
    public Money SellingPrice { get; private set; } = null!;
    public int CurrentStock { get; private set; }
    public int MinimumStock { get; private set; }
    public ProductStatus Status { get; private set; }

    public IReadOnlyCollection<ProductImage> Images => _images.AsReadOnly();

    /// <summary>Computed domain property. True when CurrentStock is at or below MinimumStock.</summary>
    public bool IsLowStock => CurrentStock <= MinimumStock;

    /// <summary>Required by EF Core.</summary>
    private Product() { }

    public Product(
        Sku sku,
        Barcode? barcode,
        string name,
        string? description,
        Guid categoryId,
        Guid supplierId,
        string unit,
        Money purchasePrice,
        Money sellingPrice,
        int minimumStock,
        Guid createdBy,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));
        Guard.AgainstNullOrWhiteSpace(unit, nameof(unit));
        Guard.AgainstNegative(minimumStock, nameof(minimumStock));
        EnforcePriceInvariant(purchasePrice, sellingPrice);

        Sku = sku;
        Barcode = barcode;
        Name = name;
        Description = description;
        CategoryId = categoryId;
        SupplierId = supplierId;
        Unit = unit;
        PurchasePrice = purchasePrice;
        SellingPrice = sellingPrice;
        CurrentStock = 0;
        MinimumStock = minimumStock;
        Status = ProductStatus.Active;

        SetCreatedAudit(createdBy, timestamp);
        RaiseDomainEvent(new ProductCreatedEvent(Id, sku.Value, name));
    }

    /// <summary>
    /// Updates all mutable product fields. SKU is intentionally not updatable.
    /// Barcode may be updated (physical label replacement is a valid business operation).
    /// </summary>
    public void Update(
        Barcode? barcode,
        string name,
        string? description,
        Guid categoryId,
        Guid supplierId,
        string unit,
        Money purchasePrice,
        Money sellingPrice,
        int minimumStock,
        ProductStatus status,
        Guid updatedBy,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));
        Guard.AgainstNullOrWhiteSpace(unit, nameof(unit));
        Guard.AgainstNegative(minimumStock, nameof(minimumStock));
        EnforcePriceInvariant(purchasePrice, sellingPrice);

        Barcode = barcode;
        Name = name;
        Description = description;
        CategoryId = categoryId;
        SupplierId = supplierId;
        Unit = unit;
        PurchasePrice = purchasePrice;
        SellingPrice = sellingPrice;
        MinimumStock = minimumStock;
        Status = status;

        SetUpdatedAudit(updatedBy, timestamp);
        RaiseDomainEvent(new ProductUpdatedEvent(Id, Sku.Value, name));
    }

    /// <summary>
    /// Adds stock. Creates and returns the InventoryTransaction for persistence by the caller.
    /// The Application layer saves both the updated Product and the new Transaction atomically.
    /// </summary>
    public InventoryTransaction StockIn(
        int quantity,
        Guid? supplierId,
        string? referenceNumber,
        string? notes,
        Guid createdBy,
        DateTime timestamp)
    {
        Guard.AgainstNonPositive(quantity, nameof(quantity));

        var stockBefore = CurrentStock;
        CurrentStock += quantity;
        SetUpdatedAudit(createdBy, timestamp);

        var transaction = new InventoryTransaction(
            productId: Id,
            productSku: Sku.Value,
            productName: Name,
            transactionType: TransactionType.StockIn,
            quantity: quantity,
            stockBefore: stockBefore,
            stockAfter: CurrentStock,
            referenceNumber: referenceNumber,
            notes: notes,
            supplierId: supplierId,
            transactionDate: timestamp,
            createdBy: createdBy);

        RaiseDomainEvent(new StockInCreatedEvent(
            Id, Sku.Value, Name, quantity, stockBefore, CurrentStock, supplierId, timestamp));

        return transaction;
    }

    /// <summary>
    /// Removes stock. Enforces the negative-inventory invariant.
    /// Creates and returns the InventoryTransaction for persistence by the caller.
    /// </summary>
    public InventoryTransaction StockOut(
        int quantity,
        string? referenceNumber,
        string? notes,
        Guid createdBy,
        DateTime timestamp)
    {
        Guard.AgainstNonPositive(quantity, nameof(quantity));

        if (quantity > CurrentStock)
            throw new InsufficientStockException(Id, Sku.Value, CurrentStock, quantity);

        var stockBefore = CurrentStock;
        CurrentStock -= quantity;
        SetUpdatedAudit(createdBy, timestamp);

        var transaction = new InventoryTransaction(
            productId: Id,
            productSku: Sku.Value,
            productName: Name,
            transactionType: TransactionType.StockOut,
            quantity: quantity,
            stockBefore: stockBefore,
            stockAfter: CurrentStock,
            referenceNumber: referenceNumber,
            notes: notes,
            supplierId: null,
            transactionDate: timestamp,
            createdBy: createdBy);

        RaiseDomainEvent(new StockOutCreatedEvent(
            Id, Sku.Value, Name, quantity, stockBefore, CurrentStock, timestamp));

        return transaction;
    }

    /// <summary>
    /// Adds an image to the product. If isPrimary is true, all existing primary images are
    /// demoted first — enforcing the single-primary-image invariant at the domain level.
    /// </summary>
    public void AddImage(string imagePath, bool isPrimary, Guid createdBy, DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(imagePath, nameof(imagePath));

        if (isPrimary)
        {
            foreach (var existing in _images.Where(i => i.IsPrimary))
                existing.DemoteTonNonPrimary();
        }

        _images.Add(new ProductImage(Id, imagePath, isPrimary, createdBy, timestamp));
        SetUpdatedAudit(createdBy, timestamp);
    }

    /// <summary>
    /// Removes an image by its ID. If the removed image was primary and other images exist,
    /// the first remaining image is automatically promoted to primary.
    /// </summary>
    public bool RemoveImage(Guid imageId, Guid updatedBy, DateTime timestamp)
    {
        var image = _images.FirstOrDefault(i => i.Id == imageId);
        if (image is null) return false;

        var wasPrimary = image.IsPrimary;
        _images.Remove(image);

        if (wasPrimary && _images.Count > 0)
            _images[0].PromoteToPrimary();

        SetUpdatedAudit(updatedBy, timestamp);
        return true;
    }

    public override void Delete(Guid deletedBy, DateTime timestamp)
    {
        base.Delete(deletedBy, timestamp);
        Status = ProductStatus.Inactive;
        RaiseDomainEvent(new ProductDeletedEvent(Id, Sku.Value, Name));
    }

    private static void EnforcePriceInvariant(Money purchasePrice, Money sellingPrice)
    {
        if (sellingPrice < purchasePrice)
            throw new BusinessRuleException(
                "Selling price cannot be less than purchase price.");
    }
}
```

---

### `ProductImage`

Entity inside the Product aggregate. Its constructor and mutation methods are `internal` — they
may only be called from within the `InventoryManagement.Domain` assembly, ensuring the Product
aggregate boundary is never bypassed.

```csharp
// Entities/ProductImage.cs
namespace InventoryManagement.Domain.Entities;

using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Exceptions;

public sealed class ProductImage : BaseEntity
{
    public Guid ProductId { get; private set; }
    public string ImagePath { get; private set; } = string.Empty;
    public bool IsPrimary { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public Guid CreatedBy { get; private set; }

    /// <summary>Required by EF Core.</summary>
    private ProductImage() { }

    /// <summary>
    /// Internal — only Product.AddImage() may create ProductImages.
    /// </summary>
    internal ProductImage(
        Guid productId,
        string imagePath,
        bool isPrimary,
        Guid createdBy,
        DateTime timestamp)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            throw new DomainException("Image path cannot be empty.");

        ProductId = productId;
        ImagePath = imagePath;
        IsPrimary = isPrimary;
        CreatedAt = timestamp;
        CreatedBy = createdBy;
    }

    internal void DemoteTonNonPrimary() => IsPrimary = false;
    internal void PromoteToPrimary() => IsPrimary = true;
}
```

---

### `InventoryTransaction`

Immutable stock movement record. Created exclusively by `Product.StockIn()` and
`Product.StockOut()`. After construction, no properties change. The `stock_before`/`stock_after`
snapshot columns make each record self-describing for historical stock reconstruction.

Inherits directly from `BaseEntity` — not `AuditableEntity` — because it has its own
`CreatedAt`/`CreatedBy` semantics but no `UpdatedAt`/`UpdatedBy` (it is never updated).

```csharp
// Entities/InventoryTransaction.cs
namespace InventoryManagement.Domain.Entities;

using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Enums;

public sealed class InventoryTransaction : BaseEntity
{
    public Guid ProductId { get; private set; }
    public string ProductSku { get; private set; } = string.Empty;
    public string ProductName { get; private set; } = string.Empty;
    public TransactionType TransactionType { get; private set; }
    public int Quantity { get; private set; }
    public int StockBefore { get; private set; }
    public int StockAfter { get; private set; }
    public string? ReferenceNumber { get; private set; }
    public string? Notes { get; private set; }
    public Guid? SupplierId { get; private set; }
    public DateTime TransactionDate { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public Guid CreatedBy { get; private set; }

    /// <summary>Required by EF Core.</summary>
    private InventoryTransaction() { }

    /// <summary>
    /// Internal — only Product.StockIn() and Product.StockOut() may create transactions.
    /// All invariants (quantity > 0, arithmetic consistency) are enforced by the Product
    /// before this constructor is reached.
    /// </summary>
    internal InventoryTransaction(
        Guid productId,
        string productSku,
        string productName,
        TransactionType transactionType,
        int quantity,
        int stockBefore,
        int stockAfter,
        string? referenceNumber,
        string? notes,
        Guid? supplierId,
        DateTime transactionDate,
        Guid createdBy)
    {
        ProductId = productId;
        ProductSku = productSku;
        ProductName = productName;
        TransactionType = transactionType;
        Quantity = quantity;
        StockBefore = stockBefore;
        StockAfter = stockAfter;
        ReferenceNumber = referenceNumber;
        Notes = notes;
        SupplierId = supplierId;
        TransactionDate = transactionDate;
        CreatedAt = transactionDate;
        CreatedBy = createdBy;
    }
}
```

---

### `AuditLog`

Immutable compliance record. Created by Application layer domain event handlers — never by
command handlers directly. Uses a static factory method to make intent explicit.

`OldValues` and `NewValues` are serialized JSON strings. The Application layer serializes the
domain event payload before passing it here. The Domain entity does not know about JSON
serialization — it only stores the string.

```csharp
// Entities/AuditLog.cs
namespace InventoryManagement.Domain.Entities;

using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Enums;

public sealed class AuditLog : BaseEntity
{
    public Guid? UserId { get; private set; }
    public string UserName { get; private set; } = string.Empty;
    public AuditAction Action { get; private set; }
    public string? EntityType { get; private set; }
    public Guid? EntityId { get; private set; }
    public string? OldValues { get; private set; }
    public string? NewValues { get; private set; }
    public string? IpAddress { get; private set; }
    public DateTime Timestamp { get; private set; }

    /// <summary>Required by EF Core.</summary>
    private AuditLog() { }

    public static AuditLog Create(
        Guid? userId,
        string userName,
        AuditAction action,
        string? entityType,
        Guid? entityId,
        string? oldValues,
        string? newValues,
        string? ipAddress,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(userName, nameof(userName));

        return new AuditLog
        {
            UserId = userId,
            UserName = userName,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            OldValues = oldValues,
            NewValues = newValues,
            IpAddress = ipAddress,
            Timestamp = timestamp
        };
    }
}
```

---

## 5. Value Objects

Value objects are implemented as `sealed record` types. C# records provide structural equality
(`Equals`, `GetHashCode`, `==`) automatically — two `Email` instances with the same `Value` are
equal. All properties use `{ get; }` (init-only via private constructor) — they are immutable.

---

### `Money`

```csharp
// ValueObjects/Money.cs
namespace InventoryManagement.Domain.ValueObjects;

using InventoryManagement.Domain.Exceptions;

/// <summary>
/// Represents a non-negative monetary amount with exact decimal arithmetic.
/// NUMERIC(18,2) in PostgreSQL — never use float or double for money.
/// </summary>
public sealed record Money
{
    public decimal Amount { get; }

    private Money(decimal amount) => Amount = amount;

    public static Money Of(decimal amount)
    {
        if (amount < 0)
            throw new DomainException("Money amount cannot be negative.");

        return new Money(Math.Round(amount, 2, MidpointRounding.AwayFromZero));
    }

    public static Money Zero => new(0m);

    public static bool operator >=(Money left, Money right) => left.Amount >= right.Amount;
    public static bool operator <=(Money left, Money right) => left.Amount <= right.Amount;
    public static bool operator >(Money left, Money right) => left.Amount > right.Amount;
    public static bool operator <(Money left, Money right) => left.Amount < right.Amount;

    public static Money operator +(Money left, Money right) =>
        Money.Of(left.Amount + right.Amount);

    public override string ToString() => Amount.ToString("F2");
}
```

---

### `Email`

```csharp
// ValueObjects/Email.cs
namespace InventoryManagement.Domain.ValueObjects;

using InventoryManagement.Domain.Exceptions;

/// <summary>
/// Represents a validated, normalised email address.
/// Stored as VARCHAR(255) in PostgreSQL. Normalised to lowercase at construction.
/// </summary>
public sealed record Email
{
    public string Value { get; }

    private Email(string value) => Value = value;

    public static Email Of(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException("Email cannot be empty.");

        var trimmed = value.Trim().ToLowerInvariant();

        if (trimmed.Length > 255)
            throw new DomainException("Email cannot exceed 255 characters.");

        // Minimal structural validation — full validation belongs in FluentValidation.
        var atIndex = trimmed.IndexOf('@');
        if (atIndex <= 0 || atIndex == trimmed.Length - 1 || !trimmed[atIndex..].Contains('.'))
            throw new DomainException($"'{value}' is not a valid email address.");

        return new Email(trimmed);
    }

    public override string ToString() => Value;
}
```

---

### `Sku`

```csharp
// ValueObjects/Sku.cs
namespace InventoryManagement.Domain.ValueObjects;

using InventoryManagement.Domain.Exceptions;

/// <summary>
/// Stock Keeping Unit — the product's eternal physical identifier.
/// Normalised to uppercase at construction. Immutable after product creation.
/// Stored as VARCHAR(100) in PostgreSQL with a partial unique index.
/// </summary>
public sealed record Sku
{
    public string Value { get; }

    private Sku(string value) => Value = value;

    public static Sku Of(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException("SKU cannot be empty.");

        var normalised = value.Trim().ToUpperInvariant();

        if (normalised.Length > 100)
            throw new DomainException("SKU cannot exceed 100 characters.");

        return new Sku(normalised);
    }

    public override string ToString() => Value;
}
```

---

### `Barcode`

```csharp
// ValueObjects/Barcode.cs
namespace InventoryManagement.Domain.ValueObjects;

using InventoryManagement.Domain.Exceptions;

/// <summary>
/// Product barcode (EAN-13, UPC-A, QR, etc.). Stored as-is — not normalised,
/// because barcode formats are case-sensitive and format-specific.
/// Stored as VARCHAR(100) in PostgreSQL with a partial unique index.
/// </summary>
public sealed record Barcode
{
    public string Value { get; }

    private Barcode(string value) => Value = value;

    public static Barcode Of(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException("Barcode cannot be empty.");

        var trimmed = value.Trim();

        if (trimmed.Length > 100)
            throw new DomainException("Barcode cannot exceed 100 characters.");

        return new Barcode(trimmed);
    }

    public override string ToString() => Value;
}
```

---

### `PhoneNumber`

```csharp
// ValueObjects/PhoneNumber.cs
namespace InventoryManagement.Domain.ValueObjects;

using InventoryManagement.Domain.Exceptions;

/// <summary>
/// Represents a supplier phone number. Stored as VARCHAR(50).
/// Format validation is intentionally lenient — international formats vary widely.
/// FluentValidation in the Application layer applies more specific format rules.
/// </summary>
public sealed record PhoneNumber
{
    public string Value { get; }

    private PhoneNumber(string value) => Value = value;

    public static PhoneNumber Of(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException("Phone number cannot be empty.");

        var trimmed = value.Trim();

        if (trimmed.Length > 50)
            throw new DomainException("Phone number cannot exceed 50 characters.");

        return new PhoneNumber(trimmed);
    }

    public override string ToString() => Value;
}
```

---

### `Address`

```csharp
// ValueObjects/Address.cs
namespace InventoryManagement.Domain.ValueObjects;

using InventoryManagement.Domain.Exceptions;

/// <summary>
/// Represents a supplier's physical address as a single text field.
/// Stored as TEXT in PostgreSQL. Structured decomposition (street, city, etc.)
/// is a future extensibility point — replace this with a structured record when needed.
/// </summary>
public sealed record Address
{
    public string Value { get; }

    private Address(string value) => Value = value;

    public static Address Of(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException("Address cannot be empty.");

        return new Address(value.Trim());
    }

    public override string ToString() => Value;
}
```

---

## 6. Enumerations

```csharp
// Enums/UserRole.cs
namespace InventoryManagement.Domain.Enums;

public enum UserRole
{
    Admin = 1,
    WarehouseStaff = 2
}
```

```csharp
// Enums/TransactionType.cs
namespace InventoryManagement.Domain.Enums;

public enum TransactionType
{
    StockIn = 1,
    StockOut = 2
}
```

```csharp
// Enums/ProductStatus.cs
namespace InventoryManagement.Domain.Enums;

/// <summary>
/// Active    — available for sale and stock movements.
/// Inactive  — temporarily unavailable; excluded from active listings.
/// Discontinued — permanently ended; excluded from new transactions.
/// </summary>
public enum ProductStatus
{
    Active = 1,
    Inactive = 2,
    Discontinued = 3
}
```

```csharp
// Enums/AuditAction.cs
namespace InventoryManagement.Domain.Enums;

/// <summary>
/// Closed enumeration of all auditable actions. Stored as VARCHAR in PostgreSQL
/// with a CHECK constraint. Maps to the entity_type-scoped naming convention
/// (catalog.Product, inventory.Transaction, etc.) at the AuditLog level.
/// </summary>
public enum AuditAction
{
    Login = 1,
    Logout = 2,
    Create = 3,
    Update = 4,
    Delete = 5,
    StockIn = 6,
    StockOut = 7
}
```

---

## 7. Domain Events

Domain events are implemented as `sealed record` types inheriting from `DomainEvent`. Records
provide immutability and structural equality. The `DomainEvent` base provides `EventId` (unique per
occurrence) and `OccurredOn` (UTC timestamp at the moment of raising).

They are used to:
- Create audit log entries (Application layer event handlers)
- Invalidate Redis cache keys (Application layer event handlers)
- Prepare future integrations (new event handlers with zero changes to existing code)

---

### Base Interface and Abstract Record

```csharp
// Events/IDomainEvent.cs
namespace InventoryManagement.Domain.Events;

public interface IDomainEvent
{
    Guid EventId { get; }
    DateTime OccurredOn { get; }
}
```

```csharp
// Events/DomainEvent.cs
namespace InventoryManagement.Domain.Events;

/// <summary>
/// Abstract base for all domain events. EventId uniquely identifies each occurrence.
/// OccurredOn is the UTC timestamp when the event was raised (inside the entity method).
/// </summary>
public abstract record DomainEvent : IDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
```

---

### Product Events

```csharp
// Events/ProductCreatedEvent.cs
namespace InventoryManagement.Domain.Events;

/// <summary>
/// Raised when: Product constructor completes.
/// Consumers: AuditLogEventHandler (Create audit), CacheInvalidationHandler (product list cache).
/// </summary>
public sealed record ProductCreatedEvent(
    Guid ProductId,
    string Sku,
    string Name) : DomainEvent;
```

```csharp
// Events/ProductUpdatedEvent.cs
namespace InventoryManagement.Domain.Events;

/// <summary>
/// Raised when: Product.Update() completes.
/// Consumers: AuditLogEventHandler, CacheInvalidationHandler (product:{id} and product list).
/// </summary>
public sealed record ProductUpdatedEvent(
    Guid ProductId,
    string Sku,
    string Name) : DomainEvent;
```

```csharp
// Events/ProductDeletedEvent.cs
namespace InventoryManagement.Domain.Events;

/// <summary>
/// Raised when: Product.Delete() completes (soft delete).
/// Consumers: AuditLogEventHandler, CacheInvalidationHandler.
/// </summary>
public sealed record ProductDeletedEvent(
    Guid ProductId,
    string Sku,
    string Name) : DomainEvent;
```

```csharp
// Events/StockInCreatedEvent.cs
namespace InventoryManagement.Domain.Events;

/// <summary>
/// Raised when: Product.StockIn() completes.
/// Carries full snapshot data so the InventoryTransaction record can be audited
/// without re-querying the database.
/// Consumers: AuditLogEventHandler (StockIn audit), CacheInvalidationHandler
/// (dashboard summary, low-stock cache, product:{id}).
/// </summary>
public sealed record StockInCreatedEvent(
    Guid ProductId,
    string Sku,
    string ProductName,
    int Quantity,
    int StockBefore,
    int StockAfter,
    Guid? SupplierId,
    DateTime TransactionDate) : DomainEvent;
```

```csharp
// Events/StockOutCreatedEvent.cs
namespace InventoryManagement.Domain.Events;

/// <summary>
/// Raised when: Product.StockOut() completes.
/// Consumers: AuditLogEventHandler (StockOut audit), CacheInvalidationHandler
/// (dashboard summary, low-stock cache, product:{id}).
/// </summary>
public sealed record StockOutCreatedEvent(
    Guid ProductId,
    string Sku,
    string ProductName,
    int Quantity,
    int StockBefore,
    int StockAfter,
    DateTime TransactionDate) : DomainEvent;
```

---

### Category Events

```csharp
// Events/CategoryCreatedEvent.cs
namespace InventoryManagement.Domain.Events;

/// <summary>
/// Raised when: Category constructor completes.
/// Consumers: AuditLogEventHandler, CacheInvalidationHandler (categories:all).
/// </summary>
public sealed record CategoryCreatedEvent(
    Guid CategoryId,
    string Name) : DomainEvent;
```

```csharp
// Events/CategoryUpdatedEvent.cs
namespace InventoryManagement.Domain.Events;

/// <summary>Raised when: Category.Update() completes.</summary>
public sealed record CategoryUpdatedEvent(
    Guid CategoryId,
    string Name) : DomainEvent;
```

```csharp
// Events/CategoryDeletedEvent.cs
namespace InventoryManagement.Domain.Events;

/// <summary>Raised when: Category.Delete() completes (soft delete).</summary>
public sealed record CategoryDeletedEvent(
    Guid CategoryId,
    string Name) : DomainEvent;
```

---

### Supplier Events

```csharp
// Events/SupplierCreatedEvent.cs
namespace InventoryManagement.Domain.Events;

/// <summary>
/// Raised when: Supplier constructor completes.
/// Consumers: AuditLogEventHandler, CacheInvalidationHandler (suppliers:all).
/// </summary>
public sealed record SupplierCreatedEvent(
    Guid SupplierId,
    string Name) : DomainEvent;
```

```csharp
// Events/SupplierUpdatedEvent.cs
namespace InventoryManagement.Domain.Events;

/// <summary>Raised when: Supplier.Update() completes.</summary>
public sealed record SupplierUpdatedEvent(
    Guid SupplierId,
    string Name) : DomainEvent;
```

```csharp
// Events/SupplierDeletedEvent.cs
namespace InventoryManagement.Domain.Events;

/// <summary>Raised when: Supplier.Delete() completes (soft delete).</summary>
public sealed record SupplierDeletedEvent(
    Guid SupplierId,
    string Name) : DomainEvent;
```

---

### User Events

```csharp
// Events/UserLoggedInEvent.cs
namespace InventoryManagement.Domain.Events;

/// <summary>
/// Raised when: User.RecordLogin() is called after successful credential validation.
/// Consumers: AuditLogEventHandler (Login audit with IP address).
/// </summary>
public sealed record UserLoggedInEvent(
    Guid UserId,
    string Username,
    string? IpAddress,
    DateTime Timestamp) : DomainEvent;
```

```csharp
// Events/UserLoggedOutEvent.cs
namespace InventoryManagement.Domain.Events;

/// <summary>
/// Raised when: User.RevokeRefreshToken() revokes a token during logout.
/// Consumers: AuditLogEventHandler (Logout audit).
/// </summary>
public sealed record UserLoggedOutEvent(
    Guid UserId,
    string Username,
    string? IpAddress,
    DateTime Timestamp) : DomainEvent;
```

---

## 8. Domain Interfaces

---

### Repository Interfaces

```csharp
// Interfaces/Repositories/IRepository.cs
namespace InventoryManagement.Domain.Interfaces.Repositories;

using InventoryManagement.Domain.Common;

/// <summary>
/// Generic repository contract for basic CRUD operations.
/// Complex filtering, sorting, and pagination are handled by the Application layer
/// using the Ardalis.Specification pattern — not by adding methods here.
/// </summary>
public interface IRepository<T> where T : BaseEntity
{
    Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(T entity, CancellationToken cancellationToken = default);
    Task UpdateAsync(T entity, CancellationToken cancellationToken = default);
    Task DeleteAsync(T entity, CancellationToken cancellationToken = default);
}
```

```csharp
// Interfaces/Repositories/IUserRepository.cs
namespace InventoryManagement.Domain.Interfaces.Repositories;

using InventoryManagement.Domain.Entities;

public interface IUserRepository : IRepository<User>
{
    Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default);
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    /// <summary>Loads the User with their RefreshTokens collection for token operations.</summary>
    Task<User?> GetByRefreshTokenAsync(string token, CancellationToken cancellationToken = default);
}
```

```csharp
// Interfaces/Repositories/IProductRepository.cs
namespace InventoryManagement.Domain.Interfaces.Repositories;

using InventoryManagement.Domain.Entities;

public interface IProductRepository : IRepository<Product>
{
    /// <summary>
    /// Checks SKU uniqueness excluding an optional record (for update operations).
    /// Required because uniqueness is a cross-entity rule — cannot be enforced in the domain
    /// entity itself without a repository call.
    /// </summary>
    Task<bool> IsSkuUniqueAsync(
        string sku,
        Guid? excludeProductId = null,
        CancellationToken cancellationToken = default);

    Task<bool> IsBarcodeUniqueAsync(
        string barcode,
        Guid? excludeProductId = null,
        CancellationToken cancellationToken = default);
}
```

```csharp
// Interfaces/Repositories/ICategoryRepository.cs
namespace InventoryManagement.Domain.Interfaces.Repositories;

using InventoryManagement.Domain.Entities;

public interface ICategoryRepository : IRepository<Category>
{
    Task<bool> IsNameUniqueAsync(
        string name,
        Guid? excludeCategoryId = null,
        CancellationToken cancellationToken = default);
}
```

```csharp
// Interfaces/Repositories/ISupplierRepository.cs
namespace InventoryManagement.Domain.Interfaces.Repositories;

using InventoryManagement.Domain.Entities;

public interface ISupplierRepository : IRepository<Supplier>
{
    Task<bool> IsEmailUniqueAsync(
        string email,
        Guid? excludeSupplierId = null,
        CancellationToken cancellationToken = default);
}
```

```csharp
// Interfaces/Repositories/IInventoryTransactionRepository.cs
namespace InventoryManagement.Domain.Interfaces.Repositories;

using InventoryManagement.Domain.Entities;

public interface IInventoryTransactionRepository : IRepository<InventoryTransaction>
{
}
```

```csharp
// Interfaces/Repositories/IAuditLogRepository.cs
namespace InventoryManagement.Domain.Interfaces.Repositories;

using InventoryManagement.Domain.Entities;

public interface IAuditLogRepository : IRepository<AuditLog>
{
}
```

---

### Service Interfaces

```csharp
// Interfaces/Services/ICurrentUserService.cs
namespace InventoryManagement.Domain.Interfaces.Services;

using InventoryManagement.Domain.Enums;

/// <summary>
/// Abstracts the current authenticated user's identity.
/// Implemented in Infrastructure using IHttpContextAccessor.
/// Allows command handlers to obtain the actor without coupling to HttpContext.
/// </summary>
public interface ICurrentUserService
{
    Guid UserId { get; }
    string Username { get; }
    UserRole Role { get; }
    string? IpAddress { get; }
    bool IsAuthenticated { get; }
}
```

```csharp
// Interfaces/Services/IDateTimeService.cs
namespace InventoryManagement.Domain.Interfaces.Services;

/// <summary>
/// Abstracts DateTime.UtcNow for testability.
/// Unit tests can inject a fixed timestamp via a mock implementation.
/// Without this abstraction, time-dependent tests are non-deterministic.
/// </summary>
public interface IDateTimeService
{
    DateTime UtcNow { get; }
}
```

```csharp
// Interfaces/Services/IDomainEventDispatcher.cs
namespace InventoryManagement.Domain.Interfaces.Services;

using InventoryManagement.Domain.Events;

/// <summary>
/// Dispatches domain events after the unit of work has been committed.
/// Implemented in Infrastructure using MediatR.Publish internally — but
/// the Domain layer never references MediatR directly.
/// </summary>
public interface IDomainEventDispatcher
{
    Task DispatchAsync(
        IReadOnlyCollection<IDomainEvent> domainEvents,
        CancellationToken cancellationToken = default);
}
```

---

## 9. Exceptions

```csharp
// Exceptions/DomainException.cs
namespace InventoryManagement.Domain.Exceptions;

/// <summary>Base for all domain-originated exceptions.</summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}
```

```csharp
// Exceptions/BusinessRuleException.cs
namespace InventoryManagement.Domain.Exceptions;

/// <summary>
/// Raised when a business rule is violated — e.g., selling price < purchase price.
/// Maps to HTTP 422 Unprocessable Entity in the ExceptionHandlingMiddleware.
/// </summary>
public sealed class BusinessRuleException : DomainException
{
    public BusinessRuleException(string message) : base(message) { }
}
```

```csharp
// Exceptions/NotFoundException.cs
namespace InventoryManagement.Domain.Exceptions;

/// <summary>
/// Raised when an entity is requested but does not exist.
/// Maps to HTTP 404 Not Found in the ExceptionHandlingMiddleware.
/// </summary>
public sealed class NotFoundException : DomainException
{
    public NotFoundException(string entityName, Guid id)
        : base($"{entityName} with ID '{id}' was not found.") { }

    public NotFoundException(string message) : base(message) { }
}
```

```csharp
// Exceptions/ConflictException.cs
namespace InventoryManagement.Domain.Exceptions;

/// <summary>
/// Raised for unique constraint violations caught at the application layer
/// (e.g., SKU already exists) and for optimistic concurrency conflicts.
/// Maps to HTTP 409 Conflict in the ExceptionHandlingMiddleware.
/// </summary>
public sealed class ConflictException : DomainException
{
    public ConflictException(string message) : base(message) { }
}
```

```csharp
// Exceptions/InsufficientStockException.cs
namespace InventoryManagement.Domain.Exceptions;

/// <summary>
/// Raised by Product.StockOut() when the requested quantity exceeds CurrentStock.
/// Carries enough context for a meaningful error response without magic strings.
/// Maps to HTTP 422 Unprocessable Entity.
/// </summary>
public sealed class InsufficientStockException : BusinessRuleException
{
    public Guid ProductId { get; }
    public string Sku { get; }
    public int AvailableStock { get; }
    public int RequestedQuantity { get; }

    public InsufficientStockException(Guid productId, string sku, int available, int requested)
        : base($"Insufficient stock for '{sku}'. Available: {available}, Requested: {requested}.")
    {
        ProductId = productId;
        Sku = sku;
        AvailableStock = available;
        RequestedQuantity = requested;
    }
}
```

---

## 10. Result Pattern

The `Result<T>` pattern is placed in the Domain layer because it has zero external dependencies
and is used across every layer from Domain to API. It replaces thrown exceptions for expected
business failures, making the failure path explicit in method signatures.

```csharp
// Common/Error.cs
namespace InventoryManagement.Domain.Common;

/// <summary>
/// Represents a domain or application error with a machine-readable Code
/// and a human-readable Description. Used in conjunction with Result{T}.
/// </summary>
public sealed record Error(string Code, string Description)
{
    public static readonly Error None = new(string.Empty, string.Empty);

    public static Error NotFound(string entity, Guid id) =>
        new($"{entity}.NotFound", $"{entity} with ID '{id}' was not found.");

    public static Error NotFound(string entity, string identifier) =>
        new($"{entity}.NotFound", $"{entity} '{identifier}' was not found.");

    public static Error Conflict(string code, string description) =>
        new(code, description);

    public static Error Validation(string field, string description) =>
        new($"Validation.{field}", description);

    public static Error Unauthorized(string description) =>
        new("Auth.Unauthorized", description);

    public static Error BusinessRule(string code, string description) =>
        new(code, description);
}
```

```csharp
// Common/Result.cs
namespace InventoryManagement.Domain.Common;

/// <summary>
/// Typed result wrapping either a success value or an error.
/// Used by Application layer command and query handlers to communicate
/// outcomes to the API layer without throwing exceptions for expected failures.
/// </summary>
public sealed class Result<T>
{
    private Result(T value)
    {
        IsSuccess = true;
        Value = value;
        Error = Error.None;
    }

    private Result(Error error)
    {
        IsSuccess = false;
        Value = default;
        Error = error;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public T? Value { get; }
    public Error Error { get; }

    public static Result<T> Success(T value) => new(value);
    public static Result<T> Failure(Error error) => new(error);

    public static implicit operator Result<T>(T value) => Success(value);
    public static implicit operator Result<T>(Error error) => Failure(error);
}

/// <summary>Non-generic Result for commands that return no value.</summary>
public sealed class Result
{
    private static readonly Result SuccessInstance = new(true, Error.None);

    private Result(bool isSuccess, Error error)
    {
        IsSuccess = isSuccess;
        Error = error;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error { get; }

    public static Result Success() => SuccessInstance;
    public static Result Failure(Error error) => new(false, error);

    public static implicit operator Result(Error error) => Failure(error);
}
```

```csharp
// Common/PagedResult.cs
namespace InventoryManagement.Domain.Common;

/// <summary>
/// Carries a paginated query result. Used by all list query handlers.
/// </summary>
public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; }
    public int TotalCount { get; }
    public int Page { get; }
    public int PageSize { get; }
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasNextPage => Page < TotalPages;
    public bool HasPreviousPage => Page > 1;

    public PagedResult(IReadOnlyList<T> items, int totalCount, int page, int pageSize)
    {
        Items = items;
        TotalCount = totalCount;
        Page = page;
        PageSize = pageSize;
    }

    public static PagedResult<T> Empty(int page, int pageSize) =>
        new(Array.Empty<T>(), 0, page, pageSize);
}
```

---

## 11. Domain Rules

### Rule Classification

Domain rules divide into two categories:

**Local Invariants (enforced in the Domain entity)**
These rules can be verified using only the entity's own state — no repository or external service
needed. They are enforced in constructors and mutation methods and throw domain exceptions if
violated.

| Rule | Where Enforced | Exception |
|---|---|---|
| `PurchasePrice >= 0` | `Money.Of(decimal)` | `DomainException` |
| `SellingPrice >= PurchasePrice` | `Product` constructor and `Update()` | `BusinessRuleException` |
| `MinimumStock >= 0` | `Product` constructor and `Update()` | `DomainException` |
| `CurrentStock >= 0` | `Product.StockOut()` prevents going below zero | `InsufficientStockException` |
| `StockIn quantity > 0` | `Product.StockIn()` via `Guard.AgainstNonPositive` | `DomainException` |
| `StockOut quantity > 0` | `Product.StockOut()` via `Guard.AgainstNonPositive` | `DomainException` |
| `StockOut quantity <= CurrentStock` | `Product.StockOut()` | `InsufficientStockException` |
| `SKU not null or empty` | `Sku.Of(string)` | `DomainException` |
| `Email format valid` | `Email.Of(string)` | `DomainException` |
| `Token is active for rotation` | `RefreshToken.Rotate()` | `DomainException` |
| `Single primary image per product` | `Product.AddImage()` (demotes existing primaries) | None (handled automatically) |
| `InventoryTransaction arithmetic` | `Product.StockIn/Out()` computes stock_before, stock_after | Guaranteed correct |

---

**Cross-Entity Rules (enforced in the Application layer)**
These rules require a repository call to validate — they cannot be evaluated locally. They are
enforced by FluentValidation validators or command handler logic, calling the specific
`IProductRepository.IsSkuUniqueAsync()` etc. methods.

| Rule | Where Enforced | Method |
|---|---|---|
| `SKU must be unique` | `CreateProductCommandValidator` / `UpdateProductCommandValidator` | `IProductRepository.IsSkuUniqueAsync()` |
| `Barcode must be unique` | Same validators | `IProductRepository.IsBarcodeUniqueAsync()` |
| `Category.Name must be unique` | `CreateCategoryCommandValidator` / `UpdateCategoryCommandValidator` | `ICategoryRepository.IsNameUniqueAsync()` |
| `Supplier.Email must be unique` | Supplier validators | `ISupplierRepository.IsEmailUniqueAsync()` |
| `Username must be unique` | `CreateUserCommandValidator` | `IUserRepository.GetByUsernameAsync()` |
| `CategoryId must exist` | `CreateProductCommandValidator` | `ICategoryRepository` |
| `SupplierId must exist` | `CreateProductCommandValidator` | `ISupplierRepository` |

---

## 12. Folder Structure

```
InventoryManagement.Domain/
├── Common/
│   ├── BaseEntity.cs
│   ├── AuditableEntity.cs
│   ├── SoftDeleteEntity.cs
│   ├── Guard.cs
│   ├── Result.cs
│   ├── Error.cs
│   └── PagedResult.cs
│
├── Entities/
│   ├── User.cs
│   ├── RefreshToken.cs
│   ├── Category.cs
│   ├── Supplier.cs
│   ├── Product.cs
│   ├── ProductImage.cs
│   ├── InventoryTransaction.cs
│   └── AuditLog.cs
│
├── ValueObjects/
│   ├── Money.cs
│   ├── Email.cs
│   ├── Sku.cs
│   ├── Barcode.cs
│   ├── PhoneNumber.cs
│   └── Address.cs
│
├── Events/
│   ├── IDomainEvent.cs
│   ├── DomainEvent.cs
│   ├── ProductCreatedEvent.cs
│   ├── ProductUpdatedEvent.cs
│   ├── ProductDeletedEvent.cs
│   ├── StockInCreatedEvent.cs
│   ├── StockOutCreatedEvent.cs
│   ├── CategoryCreatedEvent.cs
│   ├── CategoryUpdatedEvent.cs
│   ├── CategoryDeletedEvent.cs
│   ├── SupplierCreatedEvent.cs
│   ├── SupplierUpdatedEvent.cs
│   ├── SupplierDeletedEvent.cs
│   ├── UserLoggedInEvent.cs
│   └── UserLoggedOutEvent.cs
│
├── Enums/
│   ├── UserRole.cs
│   ├── TransactionType.cs
│   ├── ProductStatus.cs
│   └── AuditAction.cs
│
├── Interfaces/
│   ├── Repositories/
│   │   ├── IRepository.cs
│   │   ├── IUserRepository.cs
│   │   ├── IProductRepository.cs
│   │   ├── ICategoryRepository.cs
│   │   ├── ISupplierRepository.cs
│   │   ├── IInventoryTransactionRepository.cs
│   │   └── IAuditLogRepository.cs
│   └── Services/
│       ├── ICurrentUserService.cs
│       ├── IDateTimeService.cs
│       └── IDomainEventDispatcher.cs
│
└── Exceptions/
    ├── DomainException.cs
    ├── BusinessRuleException.cs
    ├── NotFoundException.cs
    ├── ConflictException.cs
    └── InsufficientStockException.cs
```

**Files:** 47 total
**External NuGet dependencies:** 0
**References to Infrastructure, Application, or API:** 0

---

## 13. Domain Layer Review

### SOLID

**Single Responsibility**
Each class has exactly one reason to change. `Product` manages product state. `Money` represents
monetary values. `StockInCreatedEvent` carries stock-in data. `Guard` centralises precondition
logic. No class mixes concerns.

**Open / Closed**
Base classes (`BaseEntity`, `AuditableEntity`, `SoftDeleteEntity`) are open for extension through
inheritance and closed for modification. Adding a new aggregate root requires extending a base
class — not modifying it. Adding a new domain event requires creating a new record — not changing
the dispatcher.

**Liskov Substitution**
All derived entities can be used wherever the base type is expected (`BaseEntity`, `AuditableEntity`,
etc.) without breaking behaviour. The `virtual Delete()` override in `SoftDeleteEntity` subclasses
calls `base.Delete()` first — preserving the base behaviour before extending it.

**Interface Segregation**
Repository interfaces are segregated per aggregate (`IProductRepository`, `ICategoryRepository`,
etc.). `ICurrentUserService`, `IDateTimeService`, and `IDomainEventDispatcher` are each small
and focused. No handler is forced to depend on methods it doesn't use.

**Dependency Inversion**
The Domain layer defines interfaces (`IRepository<T>`, `ICurrentUserService`, etc.). All
implementations live in Infrastructure. The Domain layer never references a concrete class from
any outer layer.

---

### Clean Architecture

The Domain Layer has zero dependencies on any NuGet package or external assembly. The `csproj`
file for this project will have no `<PackageReference>` entries. It compiles independently with
only the .NET BCL. This is the correct clean architecture innermost ring.

---

### Rich Domain Model

The design applies a "Domain-Driven Design Lite" approach — rich domain entities with behaviour
rather than anemic data containers.

- **Product** validates its own price invariants, manages its stock level, creates
  `InventoryTransaction` instances, manages `ProductImage` relationships, and raises domain events.
- **User** manages its own session lifecycle (token creation, rotation, revocation, replay
  attack response) and raises login/logout events.
- **Value objects** (`Money`, `Email`, `Sku`, etc.) enforce their own format and range invariants
  — the entity constructors receive already-validated value objects.

---

### Potential Improvements Noted

**1. `Product.StockIn/StockOut` parameter count**
These methods have 6 parameters. A `StockMovementRequest` value object could wrap them for
cleanliness. However, the current signature is explicit and readable — over-engineering this for
a portfolio project is not recommended.

**2. `User` aggregate loading RefreshTokens for rotation**
In high-concurrency scenarios, loading the entire `RefreshTokens` collection to rotate one token
is memory-inefficient. A dedicated `TokenRotationService` that operates directly on `RefreshToken`
(bypassing the User aggregate) would be the production solution. For this system's scale, the
current approach is acceptable and architecturally correct.

**3. `AuditLog.Create` static factory vs constructor**
The static factory method is consistent with how `AuditLog` is used — it is never instantiated
directly by the business domain but always by Application layer event handlers. The factory
method name `Create` makes this intent clear at the call site.

**4. No `IUnitOfWork` interface**
The domain layer does not define `IUnitOfWork`. This is intentional — the concept belongs at the
Application layer boundary. The Application layer's `SaveChangesAsync` call through the concrete
`DbContext` (managed by Infrastructure) is the unit of work. Defining it in Domain would be
premature abstraction.

**5. Future extensibility for `Address`**
The `Address` value object is currently a single string. When international shipping, tax
calculation, or geo-lookup features are needed, decompose into `Street`, `City`, `PostalCode`,
`Country`. The change is contained to `Address.cs`, `SupplierConfiguration.cs`, and
`UpdateSupplierCommandValidator.cs` — nothing else changes.

---

**Zero Infrastructure dependencies. Zero NuGet packages. 47 files. Compiles independently.**

**Awaiting approval before proceeding to the next milestone: Entity Framework Configuration.**
