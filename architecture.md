Inventory Management System — Architectural Design

> **Status**: ✅ Implemented and k6 Load Tested  
> **Current Version**: 1.0 (July 2026)  
> **Validation**: 300 VUs all endpoints pass, 500 VUs write ops 97-99% pass

---

## Implementation Notes

This architecture has been fully implemented and optimized for production use up to 300 concurrent users (500 for spike tests with expected graceful degradation).

### Current Optimizations

| Optimization | Status | Impact |
|---|---|---|
| Connection pool tuning | ✅ | Pool=100, prevents overflow at 500 VUs |
| Database retry policy | ✅ | 6 exponential retries on Npgsql, mitigates tunnel drops |
| Seeding strategy | ✅ | 500 products distributed, 0.6 VUs per product contention |
| Cache invalidation | ✅ | Domain events invalidate Redis on writes |
| k6 test optimization | ✅ | Paginated setup prevents hotspot, 155 req/s throughput |

See [PERFORMANCE.md](PERFORMANCE.md) for detailed k6 benchmark data (300/500 VU results).

---

## 1. High-Level Architecture
The system follows Clean Architecture (Robert C. Martin) with four concentric layers. Dependencies point inward — outer layers depend on inner layers, never the reverse.

Frontend is a completely separate Vite/React app that communicates only through the REST API. It has no knowledge of backend internals.

2. Solution Folder Structure
3. Project Structure (Per Layer)
3.1 — InventoryManagement.Domain
The innermost layer. Zero external NuGet dependencies. Contains all business concepts.

3.2 — InventoryManagement.Application
Orchestrates use cases. Depends only on Domain. No EF Core, no Redis, no HTTP.

3.3 — InventoryManagement.Infrastructure
Adapts all external concerns. Depends on Application and Domain.

3.4 — InventoryManagement.API
The composition root and HTTP delivery mechanism. Depends on Infrastructure and Application.

3.5 — Test Projects
3.6 — React Frontend
4. Dependency Flow
Critical rule: Application never references Infrastructure. Interfaces are defined in Domain/Application. Concrete implementations live in Infrastructure. The API project is the only place that wires them together via AddApplication() and AddInfrastructure().

5. Technology Stack
Concern	Technology
Runtime	.NET 8
Web Framework	ASP.NET Core Web API (Controllers)
ORM	Entity Framework Core 8
Database	PostgreSQL 16
Caching	Redis 7
Mediator	MediatR 12
Object Mapping	AutoMapper 13
Validation	FluentValidation 11
Specification	Ardalis.Specification 8
Authentication	JWT + Refresh Tokens
Password Hashing	BCrypt.Net-Next
Image Processing	SixLabors.ImageSharp 3
Logging	Serilog
Observability	OpenTelemetry
API Versioning	Asp.Versioning.Mvc 8
Rate Limiting	ASP.NET Core built-in
Error Format	RFC7807 ProblemDetails
API Docs	Swashbuckle (Swagger)
Health Checks	AspNetCore.HealthChecks
Frontend Framework	React 19 + Vite 6
Frontend Language	TypeScript 5
UI Library	Material UI 6
HTTP Client	Axios
Server State	TanStack Query v5
Forms	React Hook Form v7 + Zod v3
Routing	React Router 6
Unit Testing	xUnit + FluentAssertions + Moq
Integration Tests	Testcontainers + WebApplicationFactory
Test Data	Bogus
6. NuGet Packages
InventoryManagement.Domain
No NuGet packages. Pure C# — zero infrastructure coupling.

InventoryManagement.Application
Package	Purpose
MediatR 12.x	CQRS mediator
AutoMapper 13.x	DTO mapping
FluentValidation 11.x	Command/query validation
Ardalis.Specification 8.x	Specification interfaces
Microsoft.Extensions.Logging.Abstractions 8.x	ILogger<T> abstraction
InventoryManagement.Infrastructure
Package	Purpose
Microsoft.EntityFrameworkCore 8.x	ORM core
Npgsql.EntityFrameworkCore.PostgreSQL 8.x	PostgreSQL driver
Microsoft.EntityFrameworkCore.Design 8.x	Migrations tooling
Ardalis.Specification.EntityFrameworkCore 8.x	Spec → EF Core
Microsoft.Extensions.Caching.StackExchangeRedis 8.x	Redis distributed cache
Microsoft.AspNetCore.Authentication.JwtBearer 8.x	JWT middleware
BCrypt.Net-Next 4.x	Password hashing
SixLabors.ImageSharp 3.x	Image compression
Serilog.Extensions.Hosting 8.x	Serilog host integration
Serilog.Sinks.Console 5.x	Console sink
Serilog.Sinks.File 5.x	File sink
OpenTelemetry.Extensions.Hosting 1.x	OTel host setup
OpenTelemetry.Instrumentation.AspNetCore 1.x	HTTP tracing
OpenTelemetry.Instrumentation.EntityFrameworkCore 1.x	DB tracing
OpenTelemetry.Exporter.Console 1.x	Dev exporter
Bogus 34.x	Seed data generation
InventoryManagement.API
Package	Purpose
Swashbuckle.AspNetCore 6.x	Swagger UI + OpenAPI
Asp.Versioning.Mvc 8.x	API versioning
Asp.Versioning.ApiExplorer 8.x	Versioning Swagger integration
AspNetCore.HealthChecks.NpgSql 8.x	PostgreSQL health check
AspNetCore.HealthChecks.Redis 8.x	Redis health check
Test Projects
Package	Purpose
xunit 2.x	Test runner
FluentAssertions 6.x	Readable assertions
Moq 4.x	Mocking framework
Microsoft.AspNetCore.Mvc.Testing 8.x	Integration test host
Testcontainers.PostgreSql 3.x	Real PostgreSQL in Docker for tests
Bogus 34.x	Test data generation
7. Coding Standards
Rule	Detail
Language Version	C# 12 — use primary constructors, collection expressions where idiomatic
Nullability	<Nullable>enable</Nullable> in every project — treat warnings as errors
Async	Async/await all the way. Never use .Result or .Wait()
CancellationToken	Every async public method accepts and propagates CancellationToken
Class mutability	Entities: no public setters — state changes only via methods. private set or init only
Collections	Expose as IReadOnlyCollection<T>. Internal backing field is List<T>
sealed	All concrete classes that are not designed for inheritance are sealed
records	Use record for DTOs, Value Objects, Domain Events
Guard clauses	Fail fast at the top of methods before performing work
File organization	One class per file. File name matches class name
No regions	#region is forbidden
No magic strings	All string constants go in static class constants or enums
No unused code	No TODO comments, no stub implementations, no placeholder methods
XML docs	Required on all public Controller actions and public DTOs
8. Naming Conventions
Concept	Convention	Example
Solution / Namespace root	PascalCase	InventoryManagement
Project	Root.{Layer}	InventoryManagement.Domain
Class	PascalCase	ProductRepository
Interface	I + PascalCase	IProductRepository
Private field	_camelCase	_dbContext
Parameter / local	camelCase	productId
Constant	PascalCase	DefaultPageSize
Async method	Suffix Async	GetProductByIdAsync
Command	{Action}{Entity}Command	CreateProductCommand
Command Handler	{Action}{Entity}CommandHandler	CreateProductCommandHandler
Query	Get{Entity}Query / Get{Entities}Query	GetProductsQuery
Query Handler	Get{Entity}QueryHandler	GetProductsQueryHandler
Validator	{Command/Query}Validator	CreateProductCommandValidator
Specification	{Entity}{Criteria}Spec	ProductFilterSpec
DTO (read)	{Entity}Dto	ProductDto
DTO (create)	Create{Entity}Dto	CreateProductDto
DTO (update)	Update{Entity}Dto	UpdateProductDto
Domain Event	{Entity}{Action}Event	ProductCreatedEvent
Middleware	{Purpose}Middleware	ExceptionHandlingMiddleware
Background Service	{Purpose}Service	LowStockMonitorService
EF Configuration	{Entity}Configuration	ProductConfiguration
Controller	{Entities}Controller (plural)	ProductsController
API route	api/v1/{entities} (lowercase, plural)	api/v1/products
React component	PascalCase file + function	DataTable.tsx
React hook	use + PascalCase	useProducts.ts
TypeScript type	PascalCase	ProductDto
TypeScript interface	PascalCase (no I prefix)	ApiResponse<T>
9. Design Decisions
9.1 — Clean Architecture
Decision: Four-layer Clean Architecture (Domain → Application → Infrastructure → API).

Rationale: The business rules in Domain and Application are completely isolated from database, cache, HTTP, and file system concerns. This means unit tests for handlers require no database and no HTTP context — only mock implementations of the interfaces defined in Domain. When you swap PostgreSQL for another database, you rewrite only Infrastructure. When you add a gRPC endpoint, you add another delivery project — Application is untouched.

9.2 — CQRS via MediatR
Decision: All use cases are expressed as Commands (mutate state) or Queries (read state), dispatched through MediatR.

Rationale: Commands and queries have fundamentally different characteristics. Queries should be cached; commands should not. Queries can be parallelized; commands need serialization per aggregate. Separating them makes this optimization explicit. MediatR's pipeline removes cross-cutting code (validation, logging, caching) from handlers entirely, letting each handler contain only business logic.

9.3 — Generic Repository + Ardalis Specification
Decision: IRepository<T> covers only GetByIdAsync, ListAsync, AddAsync, UpdateAsync, DeleteAsync. All searching, filtering, and pagination go through Specifications passed to ListAsync.

Rationale: A repository that grows a GetProductsByStatusAndCategoryAndPriceRange method for every query combination becomes unmaintainable. Specifications are composable, testable (they are just objects), and keep the repository interface stable regardless of how many query variations are added. Ardalis.Specification provides this pattern with built-in EF Core support.

9.4 — Result Pattern
Decision: Handlers return Result<T> instead of throwing exceptions for expected failures (not found, validation, conflict).

Rationale: Exceptions are expensive and are meant for unexpected, unrecoverable conditions. Business failures like "product not found" or "SKU already exists" are expected conditions. Using Result<T> makes the failure path explicit in the method signature, forces callers to handle it, and keeps stack traces clean for actual infrastructure failures. The ExceptionHandlingMiddleware only needs to catch the truly unexpected exceptions.

9.5 — Domain Events
Decision: Entities raise domain events. The dispatcher fires them after SaveChangesAsync. Handlers for domain events create audit logs and invalidate Redis cache.

Rationale: Without domain events, the StockInCommandHandler would directly call IAuditLogService.RecordAsync(...) and ICacheService.RemoveAsync(...). Every new side effect would require editing the command handler. Domain events decouple side effects from the command handler entirely. The handler only focuses on the core mutation. Audit logging and cache invalidation are independent event handlers. Future integrations (webhooks, message brokers) are added as new event handlers — the command handler never changes.

9.6 — Soft Delete with Global EF Query Filters
Decision: Category, Supplier, and Product use soft delete. A global EF Core query filter (HasQueryFilter(x => !x.IsDeleted)) is applied on each entity.

Rationale: Physical deletes break the referential integrity of InventoryTransaction history. If a product is deleted, its historical transactions must remain readable. Soft delete preserves history. The global query filter ensures that deleted records are automatically excluded from all queries without every developer needing to remember to add .Where(x => !x.IsDeleted). Bypassing the filter is possible on specific queries using .IgnoreQueryFilters() when auditing.

9.7 — Optimistic Concurrency via RowVersion
Decision: All mutable entities carry a RowVersion (byte[]) property tracked by EF Core. On conflict, a DbUpdateConcurrencyException is caught and translated to HTTP 409 Conflict.

Rationale: Pessimistic locking (SELECT FOR UPDATE) degrades throughput. Optimistic concurrency assumes conflicts are rare (which they are for inventory items), avoids holding locks, and handles the rare conflict gracefully. The frontend receives 409 and prompts the user to refresh and reapply their change.

9.8 — Redis Cache Aside Pattern
Decision: CachingBehavior in the MediatR pipeline wraps any ICacheableQuery<T>. It checks Redis first, falls back to the database, then stores the result in Redis with a 5-minute TTL. Domain event handlers invalidate specific cache keys after mutations.

Rationale: The Cache Aside pattern gives the application full control over what is cached and when it is invalidated. It avoids the complexity of Write-Through caches and does not require a separate caching layer to understand the data model. Transactional operations (StockIn, StockOut) are never cached, preserving accuracy for inventory counts.

9.9 — JWT + Refresh Token Strategy
Decision: Access tokens have a 15-minute lifetime. Refresh tokens (7-day lifetime) are stored in the RefreshToken table with IsRevoked, ReplacedByToken, and RevokedAt fields.

Rationale: Short access token lifetime limits exposure if a token is leaked. Refresh tokens stored in the database allow server-side revocation (logout, forced sign-out on role change). The ReplacedByToken chain enables detection of refresh token reuse attacks — if a previously-used refresh token is presented, the entire token family is revoked.

9.10 — MediatR Pipeline Behaviors (Ordered)
Decision: Three behaviors are registered in this exact order:

LoggingBehavior — first in, last out (captures total time including validation)
ValidationBehavior — second (short-circuits before handler if invalid)
CachingBehavior — third (only for queries; checks cache before handler runs)
Rationale: Ordering matters. Logging must wrap everything to report total execution time. Validation must short-circuit before the handler to avoid invalid data reaching business logic. Caching must come after validation so only valid queries hit the cache.

9.11 — API Versioning
Decision: URL segment versioning (/api/v1/...). All controllers are decorated with [ApiVersion("1.0")]. The Asp.Versioning package generates separate Swagger documents per version.

Rationale: URL versioning is the most explicit and cache-friendly approach. It requires no client header negotiation. When v2 is introduced, v1 controllers remain unchanged and both versions coexist. Swagger documents are version-scoped so API consumers see only the endpoints relevant to their version.

9.12 — Rate Limiting
Decision: ASP.NET Core built-in rate limiting (no external package). Fixed window policy — 100 requests per minute per IP address. Returns HTTP 429 with Retry-After header.

Rationale: The built-in System.Threading.RateLimiting package in .NET 7+ is production-capable and eliminates the need for a third-party dependency. Fixed window is simple, predictable, and sufficient for an inventory system. Sliding window or token bucket would be appropriate for public APIs with burst tolerance requirements.

9.13 — RFC7807 ProblemDetails
Decision: All error responses (validation errors, not found, conflict, unhandled exceptions) use the standard ProblemDetails format. No custom error envelopes.

Rationale: RFC7807 is an HTTP standard. Frontend frameworks, API gateways, and monitoring tools understand it natively. Using a custom error structure forces every consumer to learn a proprietary format. ASP.NET Core 8 ships with built-in IProblemDetailsService and ValidationProblemDetails — this decision requires no custom code for the common cases.

9.14 — OpenTelemetry
Decision: Vendor-agnostic instrumentation via OpenTelemetry SDK. ASP.NET Core, EF Core, and HttpClient are instrumented. The exporter is Console in development and OTLP (for Jaeger / Grafana Tempo) in production.

Rationale: Locking observability to a specific vendor (e.g., Application Insights) forces migration when the vendor changes. OpenTelemetry is the CNCF standard. Swapping exporters requires only a one-line configuration change. Traces, metrics, and logs flow through the same pipeline.

9.15 — Image Handling
Decision: IImageService abstraction. Concrete ImageService compresses via ImageSharp and stores to the local wwwroot/images/products/ directory. Only the relative path is stored in the database.

Rationale: Storing binary image data in PostgreSQL balloons database size, degrades backup speed, and saturates connection pools. Storing only a path keeps the database lean. The IImageService abstraction means the implementation can be replaced with S3 or Azure Blob Storage by creating a new infrastructure class — no application or domain code changes.

9.16 — Background Services
Decision: Two BackgroundService implementations. LowStockMonitorService runs every 5 minutes and writes a low-stock summary to Redis. DashboardCacheRefreshService pre-warms the dashboard cache. Both are registered as IHostedService.

Rationale: Low stock detection inside a query handler would mean each dashboard load recalculates low stock from scratch. Offloading to a background service means the dashboard always reads a pre-computed value from Redis. A INotificationService interface stub is included — future implementations (email, push, Teams) drop in without changing the background service logic.

9.17 — Audit Trail via Domain Events
Decision: The AuditLog entity is written exclusively by DomainEventHandler implementations — never directly from command handlers.

Rationale: If audit logging were called directly from each command handler, adding a new auditable action would require editing multiple files. With domain events, every ProductCreatedEvent, StockInCreatedEvent, etc. triggers a dedicated AuditLogEventHandler. The audit handler serializes old/new values to JSON and writes to AuditLog. This is the same handler boundary that would publish to a message broker in a distributed system.

9.18 — Frontend Architecture
Decision: Feature-based folder organization under src/features/. Shared components in src/components/. React Context only for Auth and Theme. TanStack Query is the sole server state manager. React Hook Form + Zod handles all form state.

Rationale: Feature folders colocate everything related to a domain concept (page, hooks, types). This scales better than layer-based organization (pages/, hooks/, services/ sibling folders) which scatters related files across the tree. TanStack Query eliminates the need for Redux or Zustand for server data — it provides caching, background refetch, loading/error states, and prefetching out of the box. React Hook Form + Zod keeps form validation synchronous, typed, and schema-driven with zero re-render overhead.

9.19 — Axios Interceptors Strategy
Decision: Single Axios instance (axiosClient.ts). Request interceptor attaches Authorization: Bearer {token}. Response interceptor catches 401, silently calls /api/v1/auth/refresh-token, updates the stored token, and replays the original request — transparently to the caller.

Rationale: Without this, every API call site would need manual token refresh logic. Centralizing it in the Axios instance means all useQuery and useMutation hooks get silent token refresh for free. If refresh also fails, the user is redirected to login.

9.20 — Seed Data Strategy
Decision: Deterministic seed using fixed GUIDs in EF Core HasData(). Seed data is split into per-entity seeder classes orchestrated by DatabaseSeeder. Realistic data uses the Bogus library with a fixed seed integer for reproducibility.

Rationale: Fixed GUIDs ensure migrations are idempotent — re-running them never duplicates seed data. Bogus with a fixed seed generates the same 100 products and 200 transactions on every developer machine, ensuring consistent demo data. BCrypt hashes are pre-computed and hardcoded in UserSeeder to avoid runtime hashing during migrations.