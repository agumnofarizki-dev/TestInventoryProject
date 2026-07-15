# Interfaces

Application-layer **service abstractions** that the Infrastructure and API
layers must implement. These are contracts that the Application layer depends
on but cannot implement itself (they touch I/O, HTTP context, or databases).

## Current interfaces

| Interface | Implemented by | Purpose |
|-----------|---------------|---------|
| `IUnitOfWork` | `ApplicationDbContext` (Persistence) | Commit all pending changes atomically |

## Planned interfaces

| Interface | Implemented by | Purpose |
|-----------|---------------|---------|
| `IEmailService` | Infrastructure | Send transactional emails |
| `IFileStorageService` | Infrastructure | Upload/delete product images |
| `ICacheService` | Infrastructure | Redis read/write abstraction |
| `ICurrentUserService` | API | Resolve `HttpContext` user identity |

> **Note:** `ICurrentUserService`, `IDateTimeService`, and `IDomainEventDispatcher`
> are defined in `InventoryManagement.Domain/Interfaces/Services/` because they
> are needed by both the Domain layer (tests) and the Application layer.
> Only Application-exclusive service contracts live here.

## Dependency flow rule

```
Application.Interfaces  ←  defined here
Infrastructure          →  implements them
API                     →  also implements (e.g., ICurrentUserService via HttpContext)
```

The Application layer must never see the concrete class — only the interface.

## What does NOT belong here

- Repository interfaces → `InventoryManagement.Domain/Interfaces/Repositories/`
- Domain service interfaces → `InventoryManagement.Domain/Interfaces/Services/`
- AutoMapper profiles → `Mappings/`
