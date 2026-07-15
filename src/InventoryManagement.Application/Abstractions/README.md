# Abstractions

Abstract base classes and higher-level building blocks that handlers, validators,
and other Application types inherit from. Unlike `Common/` (which provides
marker interfaces and constants), `Abstractions/` provides **behaviour** via
abstract methods and template patterns.

## Planned contents

| Type | Purpose |
|------|---------|
| `BaseCommandHandler<TCommand, TResponse>` | Provides `CurrentUser` and `DateTime` injection; enforces `SaveChangesAsync` call |
| `BaseQueryHandler<TQuery, TResponse>` | Provides `IMapper` injection; read-only handler base |
| `BaseAuditedCommandHandler<TCommand>` | Extends `BaseCommandHandler`; automatically creates `AuditLog` entries |

## Example (illustrative — not generated yet)

```csharp
public abstract class BaseCommandHandler<TCommand, TResponse>
    : IRequestHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    protected readonly IUnitOfWork UnitOfWork;
    protected readonly ICurrentUserService CurrentUser;
    protected readonly IDateTimeService DateTime;

    protected BaseCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        IDateTimeService dateTime)
    {
        UnitOfWork = unitOfWork;
        CurrentUser = currentUser;
        DateTime = dateTime;
    }

    public abstract Task<TResponse> Handle(
        TCommand request, CancellationToken cancellationToken);
}
```

## When to use base classes vs. direct handler implementation

Use a base class when **3 or more handlers** share the same boilerplate injection
and pattern. For unique handlers, inject dependencies directly — over-abstraction
makes the code harder to read.

## What does NOT belong here

- Marker interfaces → `Common/`
- Pipeline behaviours → `Behaviors/`
- Shared utilities → `Extensions/`
