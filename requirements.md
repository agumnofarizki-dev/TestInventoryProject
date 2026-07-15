You are a Principal Solution Architect, Senior .NET Backend Engineer, and Senior Full Stack Engineer.

Your objective is to build a production-quality Inventory Management System suitable for a Senior .NET Backend Developer portfolio.

The project must prioritize:

- Maintainability
- Scalability
- Performance
- Clean Code
- SOLID Principles
- Enterprise Design
- Testability
- Readability

Do NOT generate the entire project at once.

Generate the application incrementally.

Every module must compile successfully before moving to the next module.

Never skip implementation steps.

==========================================================
TECH STACK
==========================================================

Backend

- .NET 8
- ASP.NET Core Web API (Controllers)
- Entity Framework Core 8
- PostgreSQL
- Clean Architecture
- CQRS using MediatR
- Repository Pattern
- Generic Repository
- Ardalis.Specification
- AutoMapper
- FluentValidation
- JWT Authentication
- Refresh Token
- Serilog
- Redis
- OpenTelemetry
- API Versioning
- ASP.NET Core Rate Limiting
- RFC7807 ProblemDetails
- Swagger/OpenAPI
- Health Checks
- BackgroundService

Frontend

- React 19
- Vite
- TypeScript
- React Router
- Material UI
- Axios
- TanStack Query
- React Hook Form
- Zod

Testing

- xUnit
- FluentAssertions
- Moq

Database

- PostgreSQL

==========================================================
ARCHITECTURE
==========================================================

Use

- Clean Architecture
- SOLID
- CQRS
- MediatR
- Generic Repository
- Ardalis Specification Pattern
- Dependency Injection
- Domain Events
- DTO Pattern
- Result Pattern
- Global Exception Middleware
- Validation Pipeline
- Logging Pipeline
- Caching Pipeline

Rules

Repository only handles generic CRUD operations.

Complex searching, filtering, sorting and pagination must use CQRS with Specification Pattern.

Business logic belongs only inside CommandHandlers and QueryHandlers.

Controllers must remain thin.

Controllers should only

- Receive Request
- Call MediatR
- Return Response

Never inject DbContext into Controllers.

Never put business logic inside Controllers.

==========================================================
FEATURES
==========================================================

Authentication

- Login
- Logout
- JWT Authentication
- Refresh Token
- Role Based Authorization

Roles

- Admin
- Warehouse Staff

==========================================================
DASHBOARD
==========================================================

Dashboard displays

- Total Products
- Total Categories
- Total Suppliers
- Current Inventory Value
- Total Stock In Today
- Total Stock Out Today
- Low Stock Products

Charts

- Monthly Stock In
- Monthly Stock Out
- Inventory Value by Category
- Top 10 Products

==========================================================
CATEGORY
==========================================================

CRUD

Fields

- Name
- Description

==========================================================
SUPPLIER
==========================================================

CRUD

Fields

- Name
- Email
- Phone
- Address

==========================================================
PRODUCT
==========================================================

CRUD

Fields

- SKU
- Barcode
- Name
- Description
- Category
- Supplier
- Unit
- PurchasePrice
- SellingPrice
- CurrentStock
- MinimumStock
- Image
- Status

Validation

- SKU must be unique.
- Barcode must be unique.
- SellingPrice >= PurchasePrice.
- PurchasePrice >= 0.
- Quantity > 0.

==========================================================
PRODUCT IMAGE
==========================================================

Allow uploading product images.

Automatically compress uploaded images.

Store images locally.

Save only relative image paths inside the database.

==========================================================
INVENTORY
==========================================================

Stock In

Stock Out

Automatically update CurrentStock.

Prevent negative inventory.

==========================================================
TRANSACTION HISTORY
==========================================================

Support

- Search
- Sorting
- Pagination
- Filter by Product
- Filter by Supplier
- Filter by Category
- Filter by Date
- Filter by Transaction Type

==========================================================
REPORTS
==========================================================

Generate

- Inventory Report
- Stock Movement Report
- Low Stock Report

==========================================================
LOW STOCK
==========================================================

Automatically detect

CurrentStock <= MinimumStock

Display low stock products on Dashboard.

==========================================================
AUDIT TRAIL
==========================================================

Record every

- Login
- Create
- Update
- Delete
- Stock In
- Stock Out

Store

- User
- Action
- Entity
- EntityId
- Old Value
- New Value
- Timestamp

==========================================================
SOFT DELETE
==========================================================

Category

Supplier

Product

Support

- IsDeleted
- DeletedAt
- DeletedBy

==========================================================
OPTIMISTIC CONCURRENCY
==========================================================

Use RowVersion.

Handle DbUpdateConcurrencyException.

Return HTTP 409 Conflict.

==========================================================
REDIS CACHE
==========================================================

Use Redis Cache for

- Dashboard
- Categories
- Suppliers
- Product List

Cache expiration

5 minutes

Automatically invalidate cache after

- Create
- Update
- Delete

Use Cache Aside Pattern.

Never cache transactional operations.

==========================================================
SPECIFICATION PATTERN
==========================================================

Use Ardalis Specification for

- Searching
- Filtering
- Pagination
- Sorting

Avoid large LINQ queries inside Repository.

==========================================================
CQRS
==========================================================

Commands

- Create
- Update
- Delete
- Stock In
- Stock Out

Queries

- Dashboard
- Products
- Categories
- Suppliers
- Reports
- Audit Logs

==========================================================
API VERSIONING
==========================================================

Support

/api/v1

Prepare architecture for future

/api/v2

==========================================================
RATE LIMITING
==========================================================

Configure ASP.NET Core Rate Limiting.

Limit

100 requests per minute per client.

Return proper HTTP status code when limit exceeded.

==========================================================
PROBLEM DETAILS
==========================================================

Use RFC7807 ProblemDetails.

Validation errors must return ProblemDetails.

Unhandled exceptions must return ProblemDetails.

Do not create custom error response objects.

==========================================================
OBSERVABILITY
==========================================================

Configure OpenTelemetry.

Enable

- Tracing
- Metrics
- Logging

Instrument

- ASP.NET Core
- Entity Framework Core
- HttpClient

==========================================================
LOGGING
==========================================================

Use Serilog.

Log

- Request
- Response
- Execution Time
- Unhandled Exceptions

==========================================================
BACKGROUND SERVICE
==========================================================

Create a BackgroundService that periodically

- Checks low stock products.
- Refreshes dashboard cache when needed.

Do not send emails.

Only prepare the architecture for future notification support.

==========================================================
DOMAIN EVENTS
==========================================================

Implement Domain Events.

Examples

- ProductCreatedEvent
- ProductUpdatedEvent
- StockInCreatedEvent
- StockOutCreatedEvent

Use Domain Events to

- Create Audit Logs
- Invalidate Redis Cache
- Prepare future integrations

==========================================================
DATABASE
==========================================================

Use Entity Framework Core Migration.

Seed data

- 1 Admin
- 2 Warehouse Staff
- 10 Categories
- 15 Suppliers
- 100 Products
- 200 Inventory Transactions

==========================================================
TESTING
==========================================================

Generate

- Unit Tests
- Integration Tests

Cover

- Product
- Category
- Inventory Transactions

==========================================================
FRONTEND
==========================================================

The frontend should remain intentionally simple.

The backend architecture is the primary focus.

Use

- React 19
- Vite
- TypeScript
- Material UI

Create a clean, responsive and professional admin dashboard.

Avoid unnecessary animations.

Avoid complex UI libraries.

Use React Context only for

- Authentication
- Theme

Do NOT use

- Redux
- MobX
- Zustand
- TailwindCSS
- Bootstrap

==========================================================
FRONTEND PERFORMANCE
==========================================================

Use

- React.memo
- useMemo
- useCallback
- Lazy Loading
- Route Lazy Loading
- TanStack Query Cache
- Prefetch Dashboard Data

Avoid unnecessary re-renders.

Virtualize tables only when row count exceeds 500.

==========================================================
REUSABLE COMPONENTS
==========================================================

Create reusable components

- DataTable
- SearchBox
- ConfirmDialog
- LoadingOverlay
- EmptyState
- ErrorState
- FormTextField
- FormSelect
- FormAutocomplete
- StatCard
- SnackbarProvider

==========================================================
TABLE FEATURES
==========================================================

Every table supports

- Search
- Pagination
- Sorting
- Filtering

==========================================================
FORM FEATURES
==========================================================

Every form supports

- Validation
- Loading Button
- Cancel Button
- Save Button
- Unsaved Changes Warning

==========================================================
API
==========================================================

Use Axios.

Create one reusable Axios client.

Automatically

- Attach JWT
- Refresh expired token
- Retry transient network failures
- Handle Unauthorized responses

==========================================================
API SUCCESS RESPONSE
==========================================================

Return successful responses using

{
    "success": true,
    "message": "",
    "data": {}
}

Errors must use RFC7807 ProblemDetails.

==========================================================
ERD
==========================================================

Before generating any code

1. Design the complete ERD.
2. Explain every table.
3. Explain every relationship.
4. Explain indexes.
5. Explain constraints.
6. Generate Entity classes.
7. Generate Fluent API configurations.

Wait for approval before continuing.

==========================================================
IMPLEMENTATION ORDER
==========================================================

Generate the project in the following order

1. Solution Structure
2. Folder Structure
3. ERD
4. Domain Layer
5. Entity Configuration
6. Database Migration
7. Authentication
8. Repository Layer
9. CQRS
10. Redis Cache
11. API Layer
12. React Frontend
13. Testing
14. Final Project Review

Each module must

- Compile successfully.
- Follow Clean Architecture.
- Follow SOLID principles.
- Follow .NET best practices.
- Be production-ready.
- Avoid placeholder implementations.
- Avoid TODO comments.

Always explain architectural decisions before writing code.