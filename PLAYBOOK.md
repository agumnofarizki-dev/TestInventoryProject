# Inventory Management API — Engineering Playbook

> **Version:** 1.0 — July 2026  
> **Audience:** All engineers contributing to this codebase  
> **Purpose:** Single source of truth for architectural decisions, development standards, and engineering practices

---

## Table of Contents

1. [Project Overview](#1-project-overview)
2. [Folder Structure](#2-folder-structure)
3. [Clean Architecture Rules](#3-clean-architecture-rules)
4. [Vertical Slice Architecture](#4-vertical-slice-architecture)
5. [CQRS Guidelines](#5-cqrs-guidelines)
6. [Domain Rules](#6-domain-rules)
7. [Persistence Guidelines](#7-persistence-guidelines)
8. [API Guidelines](#8-api-guidelines)
9. [Authentication & Authorization](#9-authentication--authorization)
10. [Caching Standards](#10-caching-standards)
11. [Observability Standards](#11-observability-standards)
12. [Background Jobs](#12-background-jobs)
13. [Testing Standards](#13-testing-standards)
14. [Performance Standards](#14-performance-standards)
15. [Security Standards](#15-security-standards)
16. [Coding Standards](#16-coding-standards)
17. [Development Workflow](#17-development-workflow)
18. [Git Strategy](#18-git-strategy)
19. [Production Checklist](#19-production-checklist)
20. [Future Roadmap](#20-future-roadmap)

---

## 1. Project Overview

### Purpose

Inventory Management API is a production-ready ASP.NET Core 8 REST API for managing product inventory — tracking products, categories, suppliers, and all stock movements (in, out, adjustments) with full audit trails, dashboard analytics, and reporting.

### Technology Stack

| Concern | Technology |
|---|---|
| Runtime | .NET 8 / C# 12 |
| Web framework | ASP.NET Core 8 |
| ORM | Entity Framework Core 8 |
| Database | PostgreSQL (via Npgsql) |
| Cache | Redis (via StackExchange.Redis) |
| Auth | ASP.NET Core Identity + JWT Bearer |
| Mediator | MediatR 12 |
| Validation | FluentValidation 11 |
| Mapping | AutoMapper 13 |
| Logging | Serilog (structured) |
| Observability | OpenTelemetry (traces, metrics, logs) |
| API docs | Swagger / Swashbuckle + Asp.Versioning |
| Testing | xUnit + NSubstitute + FluentAssertions |
| Load testing | k6 |

### Architecture

The project combines three complementary patterns:

- **Clean Architecture** — enforces strict dependency rules between layers
- **Vertical Slice Architecture** — organises code by feature, not layer type
- **CQRS** — separates reads (Queries) from writes (Commands) via MediatR

```
┌─────────────────────────────────────────────────────┐
│                   API (Presentation)                 │
│          Controllers · Middleware · Swagger          │
└──────────────────────┬──────────────────────────────┘
                       │ depends on
┌──────────────────────▼──────────────────────────────┐
│                    Application                       │
│      Commands · Queries · Handlers · Behaviors       │
└───────────┬──────────────────────┬──────────────────┘
            │ depends on           │ depends on
┌───────────▼──────────┐ ┌────────▼───────────────────┐
│       Domain         │ │      Interfaces             │
│   Entities · VOs     │ │  IApplicationDbContext      │
│  Business Rules      │ │  ICacheService · ICurrentUser│
└──────────────────────┘ └────────────────────────────┘
            ▲                        ▲
            │ implements             │ implements
┌───────────┴──────────┐ ┌──────────┴─────────────────┐
│     Persistence      │ │      Infrastructure          │
│  EF Core · Migrations│ │  Redis · JWT · OTel · Jobs   │
└──────────────────────┘ └─────────────────────────────┘
```

---

## 2. Folder Structure

```
TestInventoryProject/
├── src/
│   ├── InventoryManagement.API/            # HTTP presentation layer
│   ├── InventoryManagement.Application/    # Use cases, CQRS, behaviors
│   ├── InventoryManagement.Domain/         # Entities, value objects, rules
│   ├── InventoryManagement.Infrastructure/ # JWT, Redis, OTel, background jobs
│   └── InventoryManagement.Persistence/   # EF Core, migrations, configurations
├── tests/
│   ├── InventoryManagement.API.IntegrationTests/
│   └── InventoryManagement.Application.UnitTests/
├── k6/                                     # Load test scripts
├── docs/                                   # Architecture decision records
├── PERFORMANCE.md
├── PLAYBOOK.md
└── SECURITY.md
```

### `InventoryManagement.API`

The HTTP presentation layer. Owns nothing outside HTTP concerns.

```
API/
├── Controllers/          # One controller per aggregate (ProductsController, etc.)
├── Extensions/           # ServiceCollectionExtensions, ApplicationBuilderExtensions
├── Middlewares/          # ExceptionHandlingMiddleware, CorrelationIdMiddleware, SecurityHeadersMiddleware
├── OpenApi/              # SwaggerExtensions, JWT security definition
├── RateLimiting/         # RateLimitPolicies, RateLimitSettings
├── Versioning/           # ApiVersions constants
├── Properties/           # launchSettings.json
├── appsettings.json
├── appsettings.Development.json
├── appsettings.Testing.json
└── Program.cs
```

**Responsibilities:** Routing, deserialization, response serialization, rate limiting, middleware pipeline, Swagger, API versioning. No business logic.

### `InventoryManagement.Application`

All use cases. The heart of the application. No infrastructure dependencies.

```
Application/
├── Behaviors/         # MediatR pipeline behaviors
├── CacheKeys/         # Strongly-typed cache key factories per domain
├── Common/            # ICommand, IQuery, ICacheableQuery, Result, Error, PagedResult
├── Features/          # Vertical slices (one folder per use case)
│   ├── Product/
│   │   ├── Create/    # Command, Validator, Handler, Request/Response
│   │   ├── GetById/
│   │   ├── GetProducts/
│   │   ├── Search/
│   │   ├── Update/
│   │   └── Delete/
│   ├── Inventory/
│   ├── Dashboard/
│   ├── Reports/
│   ├── Category/
│   ├── Supplier/
│   └── Authentication/
├── Interfaces/        # IApplicationDbContext, ICacheService, ICurrentUser, IDateTime
├── Mappings/          # IMapFrom<T>, MappingProfile (auto-discovery)
├── Pagination/        # PaginationRequest
└── DependencyInjection.cs
```

### `InventoryManagement.Domain`

Pure business logic. Zero framework dependencies. This layer must never reference any NuGet package except BCL types.

```
Domain/
├── Common/           # BaseEntity, AuditableEntity, SoftDeleteEntity, Result, Error, Guard
├── Entities/         # Product, Category, Supplier, InventoryTransaction, ApplicationUser, etc.
├── ValueObjects/     # Money, Sku, Barcode, Email, PhoneNumber, Address
├── Enums/            # ProductStatus, TransactionType
├── Events/           # IDomainEvent, domain event records
└── Exceptions/       # DomainException, InsufficientStockException, BusinessRuleException
```

### `InventoryManagement.Infrastructure`

Implements Application interfaces. References all external services.

```
Infrastructure/
├── Authentication/    # JwtTokenService, JwtAuthenticationExtensions
├── BackgroundJobs/    # BackgroundJobBase, LowStockMonitoringService, CacheCleanupService
├── Caching/           # RedisCacheService, RedisSettings
├── Clock/             # SystemDateTimeService (IDateTime)
├── CurrentUser/       # CurrentUserService (ICurrentUser)
├── Extensions/        # AuthorizationPoliciesExtensions
├── Identity/          # IdentityService (IIdentityService), ApplicationUserClaimsPrincipalFactory
├── Observability/     # ObservabilityExtensions, ObservabilitySettings, AppMetrics, Telemetry
├── Seeding/           # IDatabaseSeeder, ISeeder, ordered seeders (Roles → Users → Categories → ...)
└── DependencyInjection.cs
```

### `InventoryManagement.Persistence`

EF Core and PostgreSQL specifics. Depends on Domain only.

```
Persistence/
├── Configurations/    # IEntityTypeConfiguration<T> per entity (snake_case, indexes, constraints)
├── Contexts/          # ApplicationDbContext (IdentityDbContext + IApplicationDbContext)
├── Extensions/        # ServiceCollectionExtensions (AddPersistence)
├── Interceptors/      # SlowQueryInterceptor
├── Migrations/        # EF Core migration files (auto-generated, do not edit manually)
└── Specifications/    # (reserved for future ISpecification pattern)
```

### `tests/InventoryManagement.Application.UnitTests`

Handler and validator unit tests. No database, no HTTP. All infrastructure is substituted with NSubstitute mocks.

```
UnitTests/
├── Features/
│   ├── Product/Commands/CreateProduct/
│   ├── Product/Commands/UpdateProduct/
│   ├── Inventory/StockIn/
│   ├── Dashboard/GetSummary/
│   └── ...
├── BackgroundJobs/
├── Infrastructure/       # CurrentUserService tests, etc.
└── Seeding/              # Seeder tests
```

### `tests/InventoryManagement.API.IntegrationTests`

Full HTTP pipeline tests using `WebApplicationFactory<Program>`. Tests route resolution, status code mapping, ProblemDetails shapes, and Location headers.

```
IntegrationTests/
├── Controllers/          # One test class per endpoint (e.g. CreateProductEndpointTests)
├── ApiWebApplicationFactory.cs        # ISender stubbed; TestAuthHandler injected
├── RealPipelineWebApplicationFactory.cs # Full pipeline with real validation behaviors
├── HealthCheckWebApplicationFactory.cs
├── TestAuthHandler.cs    # Bypasses JWT; returns fixed authenticated identity
└── NullCacheService.cs   # ICacheService no-op for integration tests
```

---

## 3. Clean Architecture Rules

### Dependency Flow

Dependencies flow inward. Outer layers depend on inner layers. Inner layers never depend on outer layers.

```
API → Application → Domain
Infrastructure → Application → Domain
Persistence → Application → Domain
```

### Allowed Dependencies

| Layer | May depend on |
|---|---|
| `Domain` | Nothing (BCL only) |
| `Application` | `Domain` only |
| `Infrastructure` | `Application`, `Domain` |
| `Persistence` | `Application`, `Domain` |
| `API` | `Application`, `Infrastructure`, `Persistence` (for DI wiring only) |

### Forbidden Dependencies

| Forbidden | Reason |
|---|---|
| `Domain` → `Application` | Domain must be framework-free |
| `Domain` → any NuGet package | Keeps domain testable and portable |
| `Application` → `Infrastructure` | Infrastructure is a detail; Application defines interfaces |
| `Application` → `Persistence` | Persistence is accessed only through `IApplicationDbContext` |
| `Application` → `Microsoft.AspNetCore.*` | Application has no HTTP knowledge |
| `Infrastructure` → `API` | No upward dependencies |
| `Persistence` → `Infrastructure` | EF Core ≠ Infrastructure concerns |

### Enforcing the Rules

The `IApplicationDbContext` interface lives in the Application layer. `ApplicationDbContext` (the concrete EF Core implementation) lives in Persistence. Handlers depend only on the interface — they never `using` anything from `Persistence` or `Infrastructure`.

```csharp
// ✅ Correct — Application handler references the interface
public sealed class CreateProductHandler(IApplicationDbContext context) { }

// ❌ Wrong — direct dependency on EF Core context class
public sealed class CreateProductHandler(ApplicationDbContext context) { }
```

---

## 4. Vertical Slice Architecture

### Principle

Every use case lives in its own folder. All artifacts for that use case (Command/Query, Validator, Handler, Request DTO, Response DTO) are co-located. You navigate by feature, not by layer.

### Folder Structure

```
Features/
└── Product/
    ├── Create/
    │   ├── CreateProductCommand.cs      # MediatR ICommand<CreateProductResponse>
    │   ├── CreateProductCommandValidator.cs  # FluentValidation AbstractValidator<T>
    │   ├── CreateProductHandler.cs      # ICommandHandler<CreateProductCommand, CreateProductResponse>
    │   ├── CreateProductRequest.cs      # API request DTO (controller input)
    │   └── CreateProductResponse.cs     # Response DTO returned to caller
    ├── GetById/
    │   ├── GetProductByIdQuery.cs       # ICacheableQuery<GetProductByIdResponse>
    │   ├── GetProductByIdHandler.cs
    │   └── GetProductByIdResponse.cs
    └── GetProducts/
        ├── GetProductsQuery.cs
        ├── GetProductsHandler.cs
        └── GetProductsResponse.cs
```

### Rules

- Each folder contains exactly one use case.
- Do not create shared "Queries" or "Commands" folders that span multiple use cases.
- Do not reference another feature's types directly — use domain entities if shared data is needed.
- Feature-specific AutoMapper profiles live inside the feature folder.
- Common response types shared across features live in `Application/Responses/`.

---

## 5. CQRS Guidelines

### Commands

Commands mutate state. They always return `Result<T>` or `Result`.

```csharp
// Command definition
public sealed record CreateProductCommand(
    string  Name,
    string? Description,
    string  Sku,
    decimal Price,
    Guid    CategoryId
) : ICommand<CreateProductResponse>, IAuthorizedRequest;

// Handler
public sealed class CreateProductHandler : ICommandHandler<CreateProductCommand, CreateProductResponse>
{
    public async Task<Result<CreateProductResponse>> Handle(
        CreateProductCommand command,
        CancellationToken    cancellationToken)
    {
        // Load → validate business rules → mutate → persist → return result
    }
}
```

**Command rules:**
- Use `sealed record` for commands — immutability and structural equality.
- Implement `IAuthorizedRequest` when authentication is required (all write operations).
- Do not query for display data inside a command handler. Return only the created/updated identifier.
- Call `SaveChangesAsync` exactly once per handler (Unit of Work).
- Invalidate relevant caches after a successful save.

### Queries

Queries read state. They never mutate. They always return `Result<T>`.

```csharp
// Cacheable query
public sealed record GetProductsQuery(int PageNumber, int PageSize)
    : ICacheableQuery<PagedResult<GetProductsResponse>>
{
    public string                CacheKey         => ProductCacheKeys.Paged(PageNumber, PageSize);
    public CacheExpirationPolicy ExpirationPolicy => CacheExpirationPolicy.Product;
    public bool                  SkipCache        => false;
}

// Handler
public sealed class GetProductsHandler : IQueryHandler<GetProductsQuery, PagedResult<GetProductsResponse>>
{
    public async Task<Result<PagedResult<GetProductsResponse>>> Handle(
        GetProductsQuery  query,
        CancellationToken cancellationToken)
    {
        var baseQuery = _context.Products
            .AsNoTracking()
            .OrderBy(p => p.Name);

        var totalCount = await baseQuery.CountAsync(cancellationToken);
        var items      = await baseQuery
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ProjectTo<GetProductsResponse>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        return PagedResult<GetProductsResponse>.Create(items, totalCount, query.PageNumber, query.PageSize);
    }
}
```

**Query rules:**
- Always use `AsNoTracking()` — queries never call `SaveChangesAsync`.
- Always use `ProjectTo<T>()` or anonymous projections for paginated lists. Never materialise full entities and then map.
- Use `Include()` only in single-entity detail queries where the navigation is actually needed in the response.

### Validators

Every command must have a validator. Validators are picked up automatically by `ValidationBehavior`.

```csharp
public sealed class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(255);

        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(0);

        RuleFor(x => x.Sku)
            .NotEmpty()
            .MaximumLength(50)
            .Matches(@"^[A-Z0-9\-]+$").WithMessage("SKU must contain only uppercase letters, digits, and hyphens.");
    }
}
```

**Validator rules:**
- Validate syntactic correctness only (format, length, required). Business-rule validation (e.g. "SKU must be unique") belongs in the handler.
- Name: `{CommandOrQueryName}Validator`.
- Register: automatic via `AddFluentValidation(assembly)` in `DependencyInjection.cs`.
- Never inject database dependencies into validators.

### Result Pattern

Every handler returns `Result<T>`. Use the factory methods on `Error` to signal failures.

```csharp
// Returning a failure
if (product is null)
    return Error.NotFound("Product.NotFound", $"Product '{id}' was not found.");

if (skuExists)
    return Error.Conflict("Product.DuplicateSku", $"SKU '{command.Sku}' already exists.");

// Returning success (implicit conversion)
return new CreateProductResponse(product.Id);
```

**Error type → HTTP status mapping:**

| `ErrorType` | Factory method | HTTP status |
|---|---|---|
| `NotFound` | `Error.NotFound(...)` | 404 |
| `Conflict` | `Error.Conflict(...)` | 409 |
| `Validation` | `Error.Validation(...)` | 422 |
| `Unauthorized` | `Error.Unauthorized(...)` | 401 |
| `Forbidden` | `Error.Forbidden(...)` | 403 |

### MediatR Pipeline Order

```
Request
  └── UnhandledExceptionBehavior   # Catches unexpected exceptions; logs Error
        └── TelemetryBehavior      # OTel span wrapping the entire inner pipeline
              └── MetricsBehavior  # OTel histogram for P50/P95/P99 per request name
                    └── LoggingBehavior  # Structured entry/exit log with timing
                          └── PerformanceBehavior  # Warns when > 500 ms
                                └── AuthorizationBehavior  # Checks IAuthorizedRequest
                                      └── ValidationBehavior  # FluentValidation
                                            └── CachingBehavior  # Redis get/set
                                                  └── Handler
```

---

## 6. Domain Rules

### Entities

All domain entities extend `BaseEntity`. Write-heavy entities additionally extend `AuditableEntity`. Entities that support logical deletion extend `SoftDeleteEntity`.

```
BaseEntity            → Id (Guid), DomainEvents
  └── AuditableEntity → CreatedAt, CreatedBy, UpdatedAt, UpdatedBy
        └── SoftDeleteEntity → IsDeleted, DeletedAt, DeletedBy
```

**Entity rules:**
- IDs are `Guid`, set at construction via `Guid.NewGuid()`. Never assigned externally.
- All setters are `private` or `private set`. State changes go through methods only.
- Constructors enforce all required invariants via Guard clauses or domain exception throws.
- Domain events are raised inside entity methods, not in handlers.

### Value Objects

Value objects are `sealed record` types. They are immutable and validate on construction.

```csharp
// ✅ Correct value object
public sealed record Money
{
    public decimal Amount { get; }
    private Money(decimal amount) => Amount = amount;

    public static Money Of(decimal amount)
    {
        if (amount < 0) throw new DomainException("Money amount cannot be negative.");
        return new Money(Math.Round(amount, 2, MidpointRounding.AwayFromZero));
    }
}

// ✅ Usage in entity
public Money Price { get; private set; }
// In constructor: Price = Money.Of(price);
```

**Value object rules:**
- Use `sealed record` — structural equality is correct and free.
- Validate in the factory method (`Of()`), not in the constructor.
- Throw `DomainException` (not `ArgumentException`) on invalid values.
- Single-scalar value objects use `HasConversion` in EF Core configuration. Multi-scalar value objects use `OwnsOne` or JSON serialization.

**Existing value objects:**

| Type | Purpose |
|---|---|
| `Money` | Non-negative decimal amount, 2 d.p. |
| `Sku` | Uppercase alphanumeric SKU, max 50 chars |
| `Barcode` | Optional product barcode |
| `Email` | Lowercase-normalised email address |
| `PhoneNumber` | Phone number with format validation |
| `Address` | Street, City, State, PostalCode, Country (serialised as JSON) |

### Rich Domain Model

Business operations live on entities as methods, not in handlers.

```csharp
// ✅ Rich domain model — logic on the entity
public InventoryTransaction StockIn(int quantity, Guid? supplierId, ...)
{
    Guard.AgainstNegativeOrZero(quantity, nameof(quantity));
    CurrentStock += quantity;
    return new InventoryTransaction(this, TransactionType.StockIn, quantity, ...);
}

// ❌ Anemic domain model — logic leaked into the handler
product.CurrentStock += command.Quantity; // Do not do this
```

### Guard Clauses

The `Guard` static class provides reusable validation for constructor arguments.

```csharp
Guard.AgainstNullOrEmpty(name, nameof(name));
Guard.AgainstExceedsLength(name, 255, nameof(name));
Guard.AgainstNegative(price, nameof(price));
```

### Domain Exceptions

Throw domain exceptions for invariant violations inside entities and value objects. The `ExceptionHandlingMiddleware` maps these to appropriate HTTP responses.

| Exception | HTTP |
|---|---|
| `DomainException` | 400 |
| `NotFoundException` | 404 |
| `ConflictException` | 409 |
| `InsufficientStockException` | 422 |
| `BusinessRuleException` | 422 |

---

## 7. Persistence Guidelines

### EF Core Conventions

- All tables are `snake_case` (e.g. `inventory_transactions`).
- All column names are `snake_case` (e.g. `created_by`).
- Enums are stored as `varchar` — human-readable and rename-safe.
- Money values are stored as `numeric(18,2)`. Never `float` or `double`.
- Timestamps are `timestamp with time zone`.
- PKs use `ValueGeneratedNever()` — IDs are set by the domain, not the database.

### Entity Configurations

Every entity has an `IEntityTypeConfiguration<T>` class in `Persistence/Configurations/`. Do not use data annotations on domain entities.

```csharp
public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products", t =>
        {
            t.HasCheckConstraint("chk_products_current_stock", "current_stock >= 0");
        });

        builder
            .ConfigureBaseEntity()           // PK, DomainEvents ignore
            .ConfigureXminConcurrencyToken() // PostgreSQL optimistic concurrency
            .ConfigureAuditableEntity()      // Audit columns + user FKs
            .ConfigureSoftDeleteEntity();    // is_deleted, deleted_at, deleted_by

        builder.Property(p => p.Sku)
            .HasConversion(sku => sku.Value, val => Sku.Of(val))
            .HasColumnName("sku")
            .HasMaxLength(50)
            .IsRequired();

        builder.HasIndex(p => p.Name)
            .HasDatabaseName("ix_products_name_trgm")
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops");
    }
}
```

### Migrations

```bash
# Create a new migration (run from the solution root)
dotnet ef migrations add <MigrationName> \
  --project src/InventoryManagement.Persistence \
  --startup-project src/InventoryManagement.API

# Apply migrations
dotnet ef database update \
  --project src/InventoryManagement.Persistence \
  --startup-project src/InventoryManagement.API
```

**Migration rules:**
- Migration names must be descriptive: `AddGinIndexOnProductName`, `AddLowStockThresholdToProducts`.
- Never edit a migration that has been merged to `main`.
- Always review the generated SQL (`script-migration`) before applying to staging/production.
- Destructive operations (dropping columns, renaming tables) require a two-phase migration: add new → migrate data → remove old.

### Interceptors

`SlowQueryInterceptor` — tags the active OTel span with `db.slow_query = true` and `db.duration_ms` when a query exceeds the configured threshold (`Observability:SlowQueryThresholdMs`, default 1 000 ms). Registered as a singleton via `IInterceptor` in the DI container.

To add a new interceptor (e.g. audit interceptor):
1. Create a class implementing `DbCommandInterceptor` or `SaveChangesInterceptor`.
2. Register it as a singleton implementing `IInterceptor` in `Persistence/Extensions/ServiceCollectionExtensions.cs`.
3. It is picked up automatically by `AddInterceptors(sp.GetServices<IInterceptor>())`.

### Soft Delete

Entities that extend `SoftDeleteEntity` are never physically deleted. The global query filter `HasQueryFilter(e => !e.IsDeleted)` hides soft-deleted rows automatically.

```csharp
// Apply in ApplicationDbContext.OnModelCreating (done via ConfigureSoftDeleteEntity)
builder.HasQueryFilter(e => !e.IsDeleted);

// In a handler — never DELETE, always soft-delete
product.Delete(userId, now);
await _context.SaveChangesAsync(cancellationToken);
```

**Rules:**
- Only `Product`, `Category`, and `Supplier` support soft delete.
- `InventoryTransaction` is immutable — rows are never deleted or updated.
- To query soft-deleted entities intentionally, call `IgnoreQueryFilters()`.

### Audit Fields

All `AuditableEntity` subclasses automatically receive `created_at`, `created_by`, `updated_at`, `updated_by` populated by the `AuditInterceptor` (via `SavingChangesInterceptor` pattern). Handlers do not set audit fields manually.

### Optimistic Concurrency

PostgreSQL `xmin` shadow property is used for optimistic concurrency on all `AuditableEntity` subclasses. EF Core throws `DbUpdateConcurrencyException` when a stale row is updated. Handle this with retry-with-backoff in command handlers where concurrent updates are expected (e.g. `StockIn`, `StockOut`).

---

## 8. API Guidelines

### Controllers

- One controller per aggregate root.
- Controllers are thin: extract the query/command from the request, send via `ISender`, and `Match` the result to an HTTP response.
- No business logic in controllers.
- All controllers inherit from `ControllerBase` (not `Controller` — no view support needed).

```csharp
[ApiController]
[ApiVersion(ApiVersions.V1)]
[Route("api/v{version:apiVersion}/[controller]")]
[EnableRateLimiting(RateLimitPolicies.ReadOnly)]
public sealed class ProductsController : ControllerBase
{
    private readonly ISender _sender;

    public ProductsController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<IActionResult> GetProducts(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize   = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _sender.Send(new GetProductsQuery(pageNumber, pageSize), cancellationToken);
        return result.Match(onSuccess: Ok, onFailure: MapErrorToResponse);
    }
}
```

### API Versioning

Versions are defined in `API/Versioning/ApiVersions.cs`. The URL segment `/api/v1/` is the version indicator. Controllers declare their version with `[ApiVersion(ApiVersions.V1)]`.

When introducing a breaking change:
1. Add `V2 = "2.0"` to `ApiVersions.cs`.
2. Create a new controller or add `[ApiVersion(ApiVersions.V2)]` alongside `[MapToApiVersion("2.0")]` on new actions.
3. Do not modify existing V1 response shapes.

### ProblemDetails (RFC 7807)

All error responses conform to RFC 7807. The `ExceptionHandlingMiddleware` translates exceptions to `ProblemDetails`.

```json
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.5.4",
  "title": "Not Found",
  "status": 404,
  "detail": "Product '00000000-...' was not found.",
  "traceId": "00-abc123-def456-01"
}
```

For validation errors (422), the `errors` extension carries field-level failures:
```json
{
  "status": 422,
  "title": "Validation Failed",
  "errors": {
    "name": ["Name is required."],
    "price": ["Price must be greater than or equal to 0."]
  }
}
```

**Rules:**
- The `traceId` field is always included so clients can quote it in bug reports.
- Stack traces are never included in production 500 responses.
- Exception type names are suppressed in production.

### Swagger

- JWT Bearer security is defined as a security scheme. Use the `Authorize` button in Swagger UI to set a token before calling protected endpoints.
- API is served at `https://localhost:{port}/` in Development (Swagger UI at root).
- Each API version has its own Swagger document tab.
- `PersistAuthorization = true` — the Bearer token survives page refreshes.

### Pagination

All list endpoints accept `pageNumber` (1-based) and `pageSize` parameters. Responses use `PagedResult<T>`:

```json
{
  "items": [...],
  "totalCount": 150,
  "page": 1,
  "pageSize": 20,
  "totalPages": 8,
  "hasNextPage": true,
  "hasPreviousPage": false
}
```

Default page size: `20`. Maximum page size: `100` (enforced by validators).

### HTTP Status Codes

| Scenario | Status |
|---|---|
| Successful read | 200 OK |
| Successful creation | 201 Created + `Location` header |
| No body | 204 No Content |
| Validation error | 422 Unprocessable Entity |
| Not found | 404 Not Found |
| Conflict (duplicate) | 409 Conflict |
| Not authenticated | 401 Unauthorized |
| Not authorized | 403 Forbidden |
| Rate limited | 429 Too Many Requests |
| Server error | 500 Internal Server Error |

---

## 9. Authentication & Authorization

### ASP.NET Core Identity

`ApplicationUser` (extends `IdentityUser<Guid>`) and `ApplicationRole` (extends `IdentityRole<Guid>`) are in the Domain layer. The Identity stores are backed by EF Core via `ApplicationDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>`.

Password policy (configured in `Persistence/Extensions/ServiceCollectionExtensions.cs`):
- Minimum 8 characters
- Requires digit, lower, upper, non-alphanumeric
- Lockout: 5 failed attempts → 15 minutes

### JWT

Tokens are issued by `JwtTokenService` (Infrastructure). Claims:

| Claim | Value |
|---|---|
| `sub` | User GUID |
| `ClaimTypes.NameIdentifier` | User GUID |
| `ClaimTypes.Name` | Username |
| `ClaimTypes.Email` | Email address |
| `ClaimTypes.Role` | Role name(s) |
| `given_name` | Full name |
| `jti` | Unique token ID |
| `iat` | Issued at |
| `nbf` | Not before |
| `exp` | Expiry (default: 60 minutes) |

Configuration (`appsettings.json`):
```json
"Jwt": {
  "Secret": "<min 32 chars, use secrets manager in production>",
  "Issuer": "InventoryManagement",
  "Audience": "InventoryManagement",
  "ExpiryMinutes": 60
}
```

`MapInboundClaims = false` is set on the JWT Bearer handler. This prevents ASP.NET Core from remapping claim names to long-form URI strings.

### ICurrentUser

`ICurrentUser` (Application interface) provides `UserId`, `UserName`, `Email`, `Roles`, and `IsAuthenticated`. Implemented by `CurrentUserService` which reads `HttpContext.User` at request scope.

```csharp
// ✅ Correct usage in a handler
var userId = _currentUser.UserId!.Value;
```

### FallbackPolicy

A global `FallbackPolicy` requires all endpoints to be authenticated unless explicitly opted out:
```csharp
builder.SetFallbackPolicy(new AuthorizationPolicyBuilder()
    .RequireAuthenticatedUser()
    .Build());
```

To make an endpoint public (e.g. health checks, login), apply `[AllowAnonymous]`.

### IAuthorizedRequest

The `AuthorizationBehavior` checks `ICurrentUser.IsAuthenticated` for any command or query that implements `IAuthorizedRequest`. Apply this interface to all commands that require authentication.

```csharp
public sealed record CreateProductCommand(...) : ICommand<CreateProductResponse>, IAuthorizedRequest;
```

Role-based and resource-based authorization checks belong inside handlers, not in the behavior.

---

## 10. Caching Standards

### Redis

Redis is configured in `appsettings.json` under the `"Redis"` section. The connection is managed by a `IConnectionMultiplexer` singleton shared between `IDistributedCache` (for standard get/set) and direct Redis operations (for prefix-based removal).

### CachingBehavior

Any query implementing `ICacheableQuery<T>` is automatically cached. The behavior:
1. On cache hit → returns the cached value; handler is bypassed.
2. On cache miss → runs the handler; stores the successful result in Redis.
3. Failed results (`IsFailure`) are never cached.
4. All cache infrastructure errors are absorbed and fall through to the handler (resilient by design).

### ICacheableQuery

```csharp
public sealed record GetProductByIdQuery(Guid Id) : ICacheableQuery<GetProductByIdResponse>
{
    public string                CacheKey         => ProductCacheKeys.ById(Id);
    public CacheExpirationPolicy ExpirationPolicy => CacheExpirationPolicy.Product;
    public bool                  SkipCache        => false;
}
```

`SkipCache = true` forces a database hit and refreshes the cache (useful for admin operations).

### Cache Keys

All cache keys are defined in strongly-typed factories in `Application/CacheKeys/`. Never use inline string literals for cache keys.

| Factory | Purpose |
|---|---|
| `ProductCacheKeys.ById(id)` | Single product |
| `ProductCacheKeys.Paged(page, size)` | Paginated product list |
| `DashboardCacheKeys.Summary()` | Dashboard summary widget |
| `DashboardCacheKeys.LowStockPaged(page, size)` | Low-stock list |
| `InventoryCacheKeys.*` | Inventory-related keys |
| `CategoryCacheKeys.*` | Category keys |
| `SupplierCacheKeys.*` | Supplier keys |

### TTL Strategy

Configured in `appsettings.json` under the `"Cache"` section:

| Policy | Default TTL | Usage |
|---|---|---|
| `Default` | 60 min | Fallback |
| `Dashboard` | 5 min | Summary counts, low-stock |
| `MasterData` | 60 min | Categories, suppliers |
| `Product` | 10 min | Products (eager invalidation) |
| `Inventory` | 5 min | Stock levels |

### Invalidation Strategy

Cache invalidation is explicit (eager). When a command mutates data, the handler calls the appropriate cache invalidation helper:

```csharp
// After updating a product
await ProductCacheKeys.InvalidateProductAsync(_cache, product.Id, cancellationToken);

// After creating a product (invalidates paged lists)
await ProductCacheKeys.InvalidateListsAsync(_cache, cancellationToken);

// After a stock movement (invalidates Dashboard + Product caches)
await DashboardCacheKeys.InvalidateAllAsync(_cache, cancellationToken);
await ProductCacheKeys.InvalidateProductAsync(_cache, command.ProductId, cancellationToken);
```

**Rule:** Any command that changes data visible in a cached query must invalidate that cache. See `PERFORMANCE.md` for identified gaps.

---

## 11. Observability Standards

### OpenTelemetry

Three signals are exported via OTLP to any W3C-compliant collector (Jaeger, Grafana Tempo, Honeycomb, Datadog):

| Signal | Provider | What is captured |
|---|---|---|
| Traces | `TelemetryBehavior`, ASP.NET Core, EF Core | HTTP requests, MediatR requests, SQL commands, cache ops |
| Metrics | `MetricsBehavior`, ASP.NET Core, .NET Runtime | Request durations, stock movements, cache hit/miss, GC, ThreadPool |
| Logs | `ILogger` via OTel log processor | Structured logs enriched with `TraceId` + `SpanId` |

### Tracing

Every MediatR request gets an OTel span via `TelemetryBehavior`. EF Core SQL commands are instrumented automatically. Cache operations are traced manually in `RedisCacheService`.

```
HTTP Span (ASP.NET Core)
  └── CreateProductCommand (TelemetryBehavior)
        └── SQL INSERT products (EF Core)
        └── Cache REMOVE Products:* (RedisCacheService)
```

Tags added to all MediatR spans: `mediator.request_name`, `mediator.request_type`.  
Tags added to DB spans: `db.statement`, `db.system`, `db.slow_query` (when threshold exceeded).

### Metrics

Custom instruments in `AppMetrics`:

| Metric name | Type | Description |
|---|---|---|
| `inventory.products.created` | Counter | Products created |
| `inventory.suppliers.created` | Counter | Suppliers created |
| `inventory.categories.created` | Counter | Categories created |
| `inventory.stock.in` | Counter | Units stocked in |
| `inventory.stock.out` | Counter | Units stocked out |
| `inventory.cache.hits` | Counter | Redis cache hits |
| `inventory.cache.misses` | Counter | Redis cache misses |
| `inventory.query.duration` | Histogram | Query latency (ms) by request name |
| `inventory.command.duration` | Histogram | Command latency (ms) by request name |

### Structured Logging

Serilog is configured at the host level. All `ILogger<T>` calls are routed through Serilog. Log format is JSON in production for ingestion by log aggregators.

**Correlation:** `CorrelationIdMiddleware` generates a `X-Correlation-ID` header (uses the incoming value if present, generates a new GUID if absent) and pushes it into Serilog's `LogContext`. Every log event in the request carries `CorrelationId` and `RequestId`.

**Request logging:** `UseSerilogRequestLogging()` writes one structured log per completed request with method, path, status code, and elapsed time.

**Log levels:**
- `Debug` — diagnostic detail (individual low-stock items, per-entity seeder output)
- `Information` — normal operational events (login, startup, seeder completion)
- `Warning` — slow queries, failed login attempts, low stock threshold crossed
- `Error` — unexpected exceptions (logged by `UnhandledExceptionBehavior`)
- `Critical` — process will terminate (logged by `Program.cs` bootstrap logger)

**Never log:** passwords, secrets, JWT token values, full SQL with parameter values, PII beyond what is required for audit.

---

## 12. Background Jobs

### Base Class

All background jobs extend `BackgroundJobBase : BackgroundService`. The base class provides:
- Timed execution loop with configurable `Interval` and `InitialDelay`
- OTel span per execution
- Structured logging (start, complete, elapsed, exception)
- Exception isolation — transient failures do not stop the loop
- `CancellationToken` propagation for clean shutdown
- Status tracking via `BackgroundJobStatusTracker` (consumed by `BackgroundJobsHealthCheck`)

### Creating a New Job

```csharp
public sealed class MyBackgroundService : BackgroundJobBase
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MyBackgroundService> _logger;
    private readonly BackgroundJobSettings _settings;

    protected override string   JobName      => "MyJob";
    protected override TimeSpan Interval     => _settings.MyJobInterval;
    protected override ILogger  Logger       => _logger;

    protected override async Task ExecuteJobAsync(CancellationToken cancellationToken)
    {
        // Create a scope for scoped services (IApplicationDbContext, ICacheService)
        await using var scope = _scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

        // Do work...
    }
}
```

### Rules

- Always use `IServiceScopeFactory` to resolve scoped services (`IApplicationDbContext`, `ICacheService`). Do not inject them directly — background services are singletons.
- Always pass `CancellationToken` to all async calls.
- Do not throw from `ExecuteJobAsync` — the base class catches and logs all exceptions.
- Jobs must be idempotent — they may run multiple times for the same data.
- Register in `DependencyInjection.cs` via `services.AddHostedService<MyBackgroundService>()`.

### Existing Jobs

| Job | Interval | Purpose |
|---|---|---|
| `LowStockMonitoringBackgroundService` | Configurable | Queries low-stock products; logs summary |
| `CacheCleanupBackgroundService` | Configurable | Removes stale Dashboard cache entries |

---

## 13. Testing Standards

### Unit Tests

Unit tests cover handlers, validators, domain entities, and value objects. All infrastructure is substituted with NSubstitute mocks.

**Framework stack:** xUnit + NSubstitute + FluentAssertions

```csharp
public sealed class CreateProductHandlerTests
{
    // Arrange once in constructor
    private readonly IApplicationDbContext _context = Substitute.For<IApplicationDbContext>();
    private readonly IMapper               _mapper  = Substitute.For<IMapper>();
    private readonly ICacheService         _cache   = Substitute.For<ICacheService>();
    private readonly CreateProductHandler  _sut;

    public CreateProductHandlerTests() =>
        _sut = new CreateProductHandler(_context, _mapper, _cache);

    [Fact]
    public async Task Handle_ValidCommand_ReturnsSuccess()
    {
        // Arrange
        SetupContext(...);
        var command = BuildCommand();

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _context.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DuplicateSku_ReturnsConflictError()
    {
        // Arrange
        SetupContextWithExistingSku("PROD-001");
        var command = BuildCommand(sku: "PROD-001");

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
    }
}
```

**Naming convention:** `{MethodName}_{Scenario}_{ExpectedOutcome}`

```
Handle_ValidCommand_ReturnsSuccess
Handle_DuplicateSku_ReturnsConflictError
Handle_CategoryNotFound_ReturnsNotFoundError
Validate_EmptyName_ReturnsValidationFailure
```

**Coverage expectations:**
- All command handlers: ≥ 90% branch coverage
- All query handlers: ≥ 80% line coverage (focus on filter/projection logic)
- All validators: 100% of validation rules tested
- Domain entities and value objects: 100% of business rules tested

### Integration Tests

Integration tests use `WebApplicationFactory<Program>`. `ISender` is replaced with an NSubstitute stub (`ApiWebApplicationFactory`). This tests the HTTP pipeline without a real database.

```csharp
public sealed class CreateProductEndpointTests
    : IClassFixture<ApiWebApplicationFactory>
{
    private readonly ApiWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public CreateProductEndpointTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
        _client  = factory.CreateClient();
    }

    [Fact]
    public async Task POST_ValidRequest_Returns201WithLocation()
    {
        // Arrange
        var productId = Guid.NewGuid();
        _factory.Sender
            .Send(Arg.Any<CreateProductCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<CreateProductResponse>.Success(new CreateProductResponse(productId)));

        // Act
        var response = await _client.PostAsJsonAsync("/api/v1/products", new { name = "Widget", ... });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();
    }

    [Fact]
    public async Task POST_HandlerReturnsConflict_Returns409WithProblemDetails()
    {
        _factory.Sender
            .Send(Arg.Any<CreateProductCommand>(), Arg.Any<CancellationToken>())
            .Returns(Error.Conflict("Product.DuplicateSku", "SKU already exists."));

        var response = await _client.PostAsJsonAsync("/api/v1/products", ValidRequest());

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Status.Should().Be(409);
    }
}
```

**What integration tests verify:**
- Route exists and resolves to the correct action
- Request body is correctly deserialized
- Status code mapping for every error type
- ProblemDetails shape (status, title, traceId)
- Location header on 201 responses
- Rate limiting policies (`429` when quota exceeded)

**What integration tests do NOT verify:**
- Business logic (that belongs in unit tests)
- Database queries (use unit tests with NSubstitute)

### Mocking Guidelines

- Use `Substitute.For<T>()` from NSubstitute.
- Pre-compute `DbSet<T>` fakes before passing to `context.DbSet.Returns(...)`. Do not inline calls to avoid NSubstitute tracking interference.
- Use `Arg.Any<T>()` for parameters that are irrelevant to the test.
- Assert interactions with `.Received(n)` and `.DidNotReceive()`.

### Test Project Configuration

- `appsettings.Testing.json` disables rate limiting (`"RateLimiting": { "Enabled": false }`).
- `NullCacheService` replaces `ICacheService` in integration tests — all cache operations are no-ops.
- `TestAuthHandler` bypasses JWT validation and injects a fixed authenticated identity.
- `TestCurrentUser.FixedUserId = aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa`.

---

## 14. Performance Standards

### Validated Capacity: 300-500 VUs

The API is k6-tested and validated for:
- **300 VUs**: 100% pass on all endpoints, 155 req/s throughput
- **500 VUs**: 97%+ pass on write operations, graceful degradation

Bottleneck is the database connection pool (100 max) + SSH tunnel latency (4s baseline), not application code.

### Always AsNoTracking on Read Paths

Every query handler must call `AsNoTracking()`. This eliminates change-tracker overhead, reduces memory allocations, and improves throughput significantly on high-frequency read paths.

```csharp
// ✅ Correct
_context.Products.AsNoTracking().Where(...).ProjectTo<T>(...)

// ❌ Wrong — change tracker allocates snapshots for no benefit
_context.Products.Where(...).ProjectTo<T>(...)
```

### Always ProjectTo on Paginated Lists

Use `ProjectTo<TDTO>()` instead of `Include()` + `Map()` for list queries. `ProjectTo` pushes column selection into the SQL `SELECT` clause, transferring only the columns the DTO needs.

```csharp
// ✅ Correct — SQL only fetches required columns
var items = await baseQuery
    .Skip(skip).Take(take)
    .ProjectTo<GetProductsResponse>(_mapper.ConfigurationProvider)
    .ToListAsync(cancellationToken);

// ❌ Wrong — loads every column including Description, CostPrice, audit fields
var entities = await baseQuery.Skip(skip).Take(take).ToListAsync(cancellationToken);
var items    = _mapper.Map<List<GetProductsResponse>>(entities);
```

### Load Testing with k6

#### Setup Phase (Required)

Every test script **must have a `setup()` function** that:

1. **Logs in as admin** — obtains JWT token for authenticated requests
2. **Fetches all product IDs** — paginates through entire catalog (not just first page)
   - Prevents VU hotspot contention (critical!)
   - Ensures even distribution across dataset

```javascript
// ✅ Correct — paginate all products, distribute across VUs
const data = { ids: [] };
for (let page = 1; page <= 20; page++) {
  const res = http.get(
    `${BASE_URL}/api/v1/products?pageNumber=${page}&pageSize=100`,
    { headers: { Authorization: `Bearer ${token}` } }
  );
  if (res.status !== 200) break;
  const products = res.json('body').data.items;
  data.ids = data.ids.concat(products.map(p => p.id));
  if (products.length < 100) break; // last page
}
return data;

// ❌ Wrong — fetches only first 50 products → all 300 VUs compete on 50 items
const res = http.get(`${BASE_URL}/api/v1/products?pageSize=50`, ...);
return { ids: res.json().data.items.map(p => p.id) };
```

#### Test Profiles

| Profile | VUs | Duration | When to Use |
|---|---|---|---|
| **Smoke** | 1 | 10s | Quick health check; PRs must pass |
| **Load** | 10 | 1m | Baseline performance validation |
| **Stress** | 300 | 1m | Peak production load; all tests should pass |
| **Spike** | 500 | 1m | 5x peak load; expect graceful degradation |

#### Running Tests

```bash
# At 300 VUs (recommended — all tests pass)
k6 run --insecure-skip-tls-verify -e VUS=300 k6/stock-in.js

# Spike test (500 VUs)
k6 run --insecure-skip-tls-verify -e VUS=500 k6/stock-out.js

# With live dashboard
$env:K6_WEB_DASHBOARD="true"
k6 run --insecure-skip-tls-verify -e VUS=300 k6/stock-in.js
# Opens http://127.0.0.1:5665
```

#### Success Criteria

- **Error rate**: `rate<0.01` (< 1% HTTP 4xx/5xx)
- **Checks passed**: 100% of application assertions pass
- **Throughput**: > 150 req/s at 300 VUs, > 150 req/s at 500 VUs
- **No panics**: API logs must have zero unhandled exceptions during test

### Pagination

All endpoints returning collections must be paginated. Validate `pageSize` with a maximum of 100 in validators. Never return unbounded collections from GET endpoints.

### PostgreSQL Indexes

**Rule:** every column used in a `WHERE` clause or `ORDER BY` that is expected to execute frequently needs an index.

Key index types in this codebase:

| Type | Use case |
|---|---|
| B-Tree (default) | Equality filters, range queries, ORDER BY |
| Partial B-Tree | Filters on non-deleted rows (`WHERE is_deleted = false`) |
| GIN + pg_trgm | LIKE '%keyword%' substring searches |
| Composite | Multi-column filters, covering indexes |

When adding a search capability on a new column, always add a GIN trigram index alongside it. The `pg_trgm` extension is already enabled.

### Redis Usage

- Queries that repeat frequently and are read-heavy are candidates for caching.
- Set TTLs short for volatile data (Dashboard: 5 min), longer for stable data (master data: 60 min).
- Invalidate caches eagerly in command handlers — do not rely solely on TTL expiry.
- Cache keys must be deterministic and include all parameters that affect the result.

### Connection Pool

The database connection pool is tuned for this setup:
- `Maximum Pool Size=100`
- `Minimum Pool Size=5`
- `Connection Idle Lifetime=30` seconds
- `Command Timeout=15` seconds

Do not increase pool size without profiling; the bottleneck is the SSH tunnel (4s latency per query), not the pool. Higher pool = more connections competing for tunnel bandwidth.

---

## 15. Security Standards

### CORS

CORS is configured via `appsettings.json` under `"Cors:AllowedOrigins"`. Only add origins that need API access. Do not use `AllowAnyOrigin()` in production.

### Security Headers

`SecurityHeadersMiddleware` adds the following headers to every response:

| Header | Value | Purpose |
|---|---|---|
| `X-Content-Type-Options` | `nosniff` | Prevent MIME sniffing |
| `X-Frame-Options` | `DENY` | Prevent clickjacking |
| `Referrer-Policy` | `strict-origin-when-cross-origin` | Limit referrer leakage |
| `X-Permitted-Cross-Domain-Policies` | `none` | Block legacy Flash policy |
| `Permissions-Policy` | (geolocation, camera etc. disabled) | Disable browser features |

The `Server` response header is suppressed in Kestrel configuration (`AddServerHeader = false`).

### HTTPS

- HTTPS redirect is always active in non-Development environments.
- The development certificate is trusted via `dotnet dev-certs https --trust`.
- HSTS is applied in production via `app.UseHsts()`.

### Secrets Management

| Environment | Secret storage |
|---|---|
| Development | `appsettings.Development.json` (not committed) or `dotnet user-secrets` |
| Staging/Production | Environment variables or cloud secret manager (AWS Secrets Manager, Azure Key Vault) |

**Never commit secrets to source control.** The `appsettings.Development.json` file is in `.gitignore`. Use `dotnet user-secrets set "Jwt:Secret" "..."` for local development.

### Authorization

- All endpoints require authentication by default via `FallbackPolicy`.
- To make an endpoint anonymous (health checks, login), apply `[AllowAnonymous]`.
- Role-based authorization uses `[Authorize(Roles = "Admin")]` or policy-based authorization.
- Fine-grained resource authorization is checked inside handlers after loading the entity.

### File Upload Security

If file uploads are introduced:
- Validate `Content-Type` against an allowlist.
- Validate the file header (magic bytes), not just the extension.
- Cap file size at the server level (`MaxRequestBodySize`).
- Store files in object storage (S3/Azure Blob), never in `wwwroot`.
- Never serve uploaded files from the same origin as the API without sanitisation.

### Input Validation

- All command inputs are validated by FluentValidation before reaching handlers.
- Parameterised queries via EF Core prevent SQL injection — never concatenate user input into SQL strings.
- Output is never interpolated into SQL. Use `EF.Functions.Like(column, @parameter)` for LIKE patterns.

---

## 16. Coding Standards

### Naming Conventions

| Artifact | Convention | Example |
|---|---|---|
| Classes, interfaces, enums | PascalCase | `ProductsController`, `ICacheService` |
| Methods, properties | PascalCase | `GetProductById`, `TotalCount` |
| Parameters, local variables | camelCase | `cancellationToken`, `totalCount` |
| Private fields | `_camelCase` | `_context`, `_logger` |
| Constants | PascalCase | `SectionName`, `AdminUserName` |
| DB columns | snake_case | `created_by`, `is_deleted` |
| DB tables | snake_case | `inventory_transactions` |
| Commands | `{Action}{Entity}Command` | `CreateProductCommand` |
| Queries | `Get{Entity}Query` | `GetProductsQuery` |
| Handlers | `{CommandOrQuery}Handler` | `CreateProductHandler` |
| Validators | `{CommandOrQuery}Validator` | `CreateProductCommandValidator` |
| Response DTOs | `{Action}{Entity}Response` | `CreateProductResponse` |
| Cache key classes | `{Entity}CacheKeys` | `ProductCacheKeys` |

### Async Usage

- All I/O operations must be `async`. Never use `.Result` or `.Wait()` on Tasks.
- Always pass `CancellationToken` through the full call stack from controller to EF Core.
- Use `await using` for `IAsyncDisposable` (e.g. scoped service factory).
- Use `Task.WhenAll` for independent parallel async operations.

```csharp
// ✅ Correct
var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

// ❌ Wrong — blocks thread pool, ignores cancellation
var product = _context.Products.FirstOrDefault(p => p.Id == id);
```

### CancellationToken

Every `async` method in the Application, Infrastructure, and Persistence layers must accept and propagate `CancellationToken`. This enables clean shutdown of background tasks and cancellation of in-flight database queries.

```csharp
// ✅ Every async call receives the token
public async Task<Result<T>> Handle(TRequest request, CancellationToken cancellationToken)
{
    var entity = await _context.Entities.FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);
    await _context.SaveChangesAsync(cancellationToken);
    await _cache.RemoveAsync(key, cancellationToken);
}
```

### Dependency Injection

- Inject interfaces, never concrete implementations.
- Use constructor injection exclusively. Avoid property injection and service locator patterns.
- Declare lifetimes explicitly: `Scoped` for per-request services, `Singleton` for stateless shared services (cache service, JWT token service), `Transient` for lightweight factory-style services.
- Background jobs are singletons — use `IServiceScopeFactory` to resolve scoped services inside them.

### SOLID Principles

| Principle | Application in this codebase |
|---|---|
| **Single Responsibility** | One handler per use case; one configuration per entity |
| **Open/Closed** | New behaviors added to pipeline without touching handlers; new seeders added without touching `DatabaseSeeder` |
| **Liskov Substitution** | `IApplicationDbContext` is fully substitutable with NSubstitute in tests |
| **Interface Segregation** | Separate `ICacheService`, `ICurrentUser`, `IDateTime`, `IIdentityService` — no fat interfaces |
| **Dependency Inversion** | Application layer defines interfaces; Infrastructure/Persistence implement them |

### Error Handling

- Use the `Result<T>` pattern for expected business failures (not found, conflict, insufficient stock).
- Use exceptions only for unexpected failures (database unavailable, null reference, invalid state).
- Never catch exceptions silently. Either handle, rethrow, or log.
- Domain exceptions are caught by `ExceptionHandlingMiddleware` and mapped to ProblemDetails.
- `UnhandledExceptionBehavior` catches all unexpected exceptions from the MediatR pipeline and logs them at `Error` level.

---

## 17. Development Workflow

### Feature Development Flow

```
1. Create feature branch from main
       git checkout -b feat/inventory-adjustment

2. Add migration (if schema change needed)
       dotnet ef migrations add AddAdjustmentReason

3. Implement the vertical slice
       Features/Inventory/StockAdjustment/
         StockAdjustmentCommand.cs
         StockAdjustmentCommandValidator.cs
         StockAdjustmentHandler.cs
         StockAdjustmentRequest.cs
         StockAdjustmentResponse.cs

4. Add controller action
       InventoryController → POST /inventory/adjustment

5. Write unit tests
       UnitTests/Features/Inventory/StockAdjustment/

6. Write integration tests
       IntegrationTests/Controllers/StockAdjustmentEndpointTests.cs

7. Run all tests
       dotnet test

8. Open PR against main
```

### Migration Process

```bash
# 1. Add migration
dotnet ef migrations add <DescriptiveName> \
  --project src/InventoryManagement.Persistence \
  --startup-project src/InventoryManagement.API

# 2. Review generated migration file — check for unintended table drops
# 3. Generate SQL script for DBA review
dotnet ef script <PreviousMigration> <NewMigration> \
  --project src/InventoryManagement.Persistence \
  --startup-project src/InventoryManagement.API

# 4. Apply to local database
dotnet ef database update \
  --project src/InventoryManagement.Persistence \
  --startup-project src/InventoryManagement.API
```

**Migration naming:** `{Verb}{Entity}{Description}` — e.g. `AddGinIndexOnProductName`, `AddContactPersonToSupplier`, `CreateInventoryTransactionsTable`.

### Seed Process

Seeders run only in the `Development` environment (guarded in `Program.cs`). They are idempotent — running twice produces the same result.

Seeder order (controlled by `ISeeder.Order`):

| Order | Seeder | Seeds |
|---|---|---|
| 1 | `RoleSeeder` | Admin role |
| 2 | `UserSeeder` | Admin user |
| 3 | `CategorySeeder` | 5 categories |
| 4 | `SupplierSeeder` | 10 suppliers |
| 5 | `ProductSeeder` | 20 products |
| 6 | `InventorySeeder` | Initial stock transactions |

To add a new seeder:
1. Create a class implementing `ISeeder` with a unique `Order` value.
2. Register it in `Infrastructure/DependencyInjection.cs`.
3. No changes to `DatabaseSeeder.cs` needed — it discovers all `ISeeder` implementations.

### Testing Process

```bash
# Run all tests
dotnet test

# Run only unit tests
dotnet test tests/InventoryManagement.Application.UnitTests

# Run only integration tests
dotnet test tests/InventoryManagement.API.IntegrationTests

# Run with coverage
dotnet test --collect:"XPlat Code Coverage"

# Run a specific test
dotnet test --filter "FullyQualifiedName~CreateProductHandlerTests"
```

### Code Review Checklist

- [ ] Does the change follow the vertical slice structure?
- [ ] Is there a validator for every new command?
- [ ] Does the handler use `AsNoTracking()` on all reads?
- [ ] Does the handler use `ProjectTo<T>()` on paginated list queries?
- [ ] Does the handler pass `CancellationToken` to all async calls?
- [ ] Are new cache entries invalidated after relevant commands?
- [ ] Does the handler inject the interface (`IApplicationDbContext`), not the concrete class?
- [ ] Is `IAuthorizedRequest` applied to commands that require authentication?
- [ ] Are unit tests present for all new handlers and validators?
- [ ] Are integration tests present for all new API endpoints?
- [ ] Is the migration idempotent and reversible?
- [ ] Are secrets handled correctly (not hardcoded)?
- [ ] Are error responses using the correct `Error` factory method?

---

## 18. Git Strategy

### Branch Naming

```
feat/{short-description}     # New feature
fix/{short-description}      # Bug fix
chore/{short-description}    # Dependency updates, tooling, refactoring
docs/{short-description}     # Documentation only
test/{short-description}     # Tests only
perf/{short-description}     # Performance improvements
hotfix/{short-description}   # Emergency production fix
```

Examples:
```
feat/stock-adjustment-endpoint
fix/low-stock-cache-invalidation
chore/update-efcore-8-1
perf/add-gin-index-supplier-search
```

### Commit Message Conventions

Follow Conventional Commits:

```
<type>(<scope>): <short summary>

[optional body]

[optional footer: BREAKING CHANGE or closes #issue]
```

Types: `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`, `chore`, `ci`

Examples:
```
feat(inventory): add stock adjustment endpoint with mandatory reason
fix(cache): invalidate dashboard cache after stock-in operation
perf(search): add GIN trigram index on suppliers name column
test(product): add unit tests for duplicate SKU conflict scenario
chore(deps): upgrade StackExchange.Redis to 2.8.0
```

### Pull Request Checklist

```
## Summary
Brief description of the change and the problem it solves.

## Type of Change
- [ ] New feature
- [ ] Bug fix
- [ ] Performance improvement
- [ ] Refactoring (no behavior change)
- [ ] Documentation

## Checklist
- [ ] Tests added (unit + integration)
- [ ] All existing tests pass: `dotnet test`
- [ ] Migration reviewed (if applicable)
- [ ] No secrets committed
- [ ] PERFORMANCE.md updated (if caching/indexing affected)
- [ ] PLAYBOOK.md updated (if new patterns introduced)

## Related Issues
Closes #<issue-number>
```

**PR size:** aim for < 400 lines changed per PR. Large PRs are harder to review and harder to revert.

**Squash merge:** use squash merge to main to keep the commit history clean.

---

## 19. Production Checklist

### Before Every Deployment

#### Database
- [ ] All pending migrations are included in the release.
- [ ] `dotnet ef migrations script` has been reviewed by a developer.
- [ ] Destructive migrations (column drops) follow the two-phase pattern.
- [ ] No migration `Up()` method contains hardcoded data that may conflict with existing rows.
- [ ] Database connection string is stored in the secret manager, not in `appsettings.json`.

#### Health Checks
- [ ] `/health/ready` returns 200 (PostgreSQL + Redis reachable).
- [ ] `/health/live` returns 200 (self-check passes).
- [ ] Health check endpoints are reachable from the load balancer.
- [ ] Background job health checks report within their freshness window.

#### Logging
- [ ] Serilog is configured to write to the production log sink (Seq, Loki, Datadog, etc.).
- [ ] Log level in production is `Warning` or above (not `Debug`).
- [ ] `ASPNETCORE_ENVIRONMENT` is set to `Production`.
- [ ] Structured log format is JSON.

#### Redis
- [ ] Redis connection string is correct for the production cluster.
- [ ] `RedisSettings.InstanceName` is set to a unique prefix for this deployment.
- [ ] Redis is accessible from the application server.
- [ ] A Redis eviction policy (`allkeys-lru` or `volatile-lru`) is configured.

#### OpenTelemetry
- [ ] `Observability:OtlpEndpoint` points to the production collector.
- [ ] Trace sampling ratio is set (`SamplingRatio: 0.1` recommended for production).
- [ ] `ServiceName` and `Environment` are correctly set in `ObservabilitySettings`.

#### Security
- [ ] JWT `Secret` is a strong random value (min 32 chars), stored in secret manager.
- [ ] `Jwt:ExpiryMinutes` is appropriate for the security posture (default: 60).
- [ ] CORS origins contain only legitimate frontend origins.
- [ ] `Cors:AllowedOrigins` does not contain `*`.
- [ ] Rate limiting is enabled (`"RateLimiting": { "Enabled": true }`).
- [ ] HTTPS is enforced (certificate is valid, HSTS is enabled).
- [ ] `AddServerHeader = false` is active.

#### Performance
- [ ] All GIN trigram indexes are present in the applied migrations.
- [ ] `SlowQueryThresholdMs` is set to an appropriate value (e.g. 500 ms).
- [ ] Cache TTLs are tuned for the production write frequency.
- [ ] Response compression is enabled.

#### Deployment
- [ ] `ASPNETCORE_ENVIRONMENT=Production` is set.
- [ ] Seeding does NOT run in Production (check `Program.cs` guard).
- [ ] Swagger UI is NOT exposed in Production.
- [ ] Application starts and `/health/ready` returns 200 within the startup grace period.
- [ ] Rollback plan is documented.

---

## 20. Future Roadmap

### Docker & Container Support

**Recommended next step.** Add a `Dockerfile` and `docker-compose.yml` so the full stack (API + PostgreSQL + Redis) runs locally with a single command.

```
docker-compose up
```

Include separate compose files for development (with hot-reload) and integration testing (isolated database per test run).

### CI/CD Pipeline

Recommended pipeline stages:
1. `build` — `dotnet build --no-restore`
2. `test` — `dotnet test --collect:"XPlat Code Coverage"`
3. `coverage-gate` — fail if coverage drops below threshold
4. `publish` — `dotnet publish -c Release`
5. `docker-build` — build and tag Docker image
6. `deploy-staging` — apply migrations, deploy to staging
7. `smoke-test` — run `k6/smoke.js` against staging
8. `deploy-production` — gated by manual approval

**Tools:** GitHub Actions, Azure DevOps, or GitLab CI.

### Kubernetes (K8s)

When deploying to Kubernetes:
- Health check endpoints (`/health/live`, `/health/ready`) map directly to `livenessProbe` and `readinessProbe`.
- Horizontal Pod Autoscaler (HPA) on CPU + custom metric (`inventory.query.duration` p95).
- Redis Cluster or AWS ElastiCache for distributed cache.
- Sealed Secrets or External Secrets Operator for secret management.
- Istio or Linkerd service mesh for mTLS between services.

### Message Broker / Event-Driven Architecture

When the product scales to multiple services, introduce a message broker (RabbitMQ, Kafka, or Azure Service Bus) for:
- Publishing domain events (e.g. `StockDepleted`, `ProductCreated`) to other services.
- Decoupling notification delivery (email alerts, Slack messages) from the command handler.
- Reliable event delivery with retry and dead-letter queues.

The codebase already has `IDomainEvent` and `RaiseDomainEvent()` on `BaseEntity`. The next step is wiring an `IDomainEventDispatcher` in the `SaveChangesInterceptor` to publish events after `SaveChangesAsync`.

### Distributed Cache Improvements

- Replace prefix-based `RemoveByPrefixAsync` (which scans Redis keyspace) with a Redis `SET`-based tag pattern for efficient group invalidation.
- Introduce a cache warming job that pre-populates high-hit entries at startup.
- Consider read-through caching for the most expensive queries.

### Microservices Decomposition

When the product warrants decomposition, natural service boundaries are:

| Service | Responsibilities |
|---|---|
| `ProductService` | Product catalog, categories |
| `InventoryService` | Stock levels, transactions |
| `SupplierService` | Supplier management |
| `ReportingService` | Read-optimised reporting (separate DB, event-sourced) |
| `NotificationService` | Email, Slack, push on business events |
| `IdentityService` | Auth, user management |

Shared data (Product IDs, Supplier IDs) should be referenced by ID only — each service owns its data.

---

## Appendix: Principal Architect Review

*The following gaps were identified during an architecture review of this playbook and should be addressed in future iterations.*

### Missing Standards

**1. Database Connection Resiliency**  
EF Core's `EnableRetryOnFailure` is not mentioned. Production PostgreSQL connections should be configured with automatic retry on transient failures (connection timeouts, deadlocks). Add to `AddDbContext` configuration.

**2. Idempotency Keys for Write Operations**  
High-value commands (`StockIn`, `StockOut`) should support an idempotency key header (`Idempotency-Key: <uuid>`) to prevent duplicate submissions from network retries. Store idempotency results in Redis with a 24-hour TTL.

**3. Concurrency Conflict Retry Policy**  
The codebase uses PostgreSQL `xmin` for optimistic concurrency but no retry policy is documented for `DbUpdateConcurrencyException`. All stock mutation handlers should implement retry-with-exponential-backoff (max 3 attempts) using Polly or a custom retry helper.

**4. Outbox Pattern for Domain Events**  
Domain events raised by entities are currently not dispatched. When event publishing is introduced, use the Transactional Outbox pattern to guarantee at-least-once delivery: save the event to an `outbox` table in the same transaction as the business data, then dispatch asynchronously.

**5. API Response Envelope vs. Direct Response**  
There is no documented decision on whether the API uses a consistent response envelope or returns domain objects directly. The current implementation returns domain objects directly (preferred for REST APIs). Document this decision explicitly to prevent future inconsistency.

**6. Structured Error Codes Registry**  
Error codes follow the `{Entity}.{Issue}` convention but there is no central registry. A growing team will produce inconsistent codes. Add an `ErrorCodes.cs` file per domain that centralises all codes as constants.

**7. API Deprecation Policy**  
The API versioning strategy covers adding versions but not deprecating old ones. Document the deprecation lifecycle: `Deprecated` header, sunset date, migration guide, and removal timeline.

**8. Load Test Baseline Tracking**  
k6 scripts exist but there is no policy on storing baseline results and tracking regressions. Integrate k6 HTML reports into the CI pipeline and fail the build if P95 degrades by more than 20% from the baseline.

**9. Database Backup and Recovery Testing**  
No backup strategy or recovery time objective (RTO/RPO) is documented. Define backup frequency, retention, and a periodic restore-to-sandbox test.

**10. Dependency Update Policy**  
No policy for keeping NuGet dependencies current. Define a schedule (monthly automated PR via Dependabot or Renovate) and a process for evaluating breaking changes.
