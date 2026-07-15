# Authorization

Resource-based authorization logic that lives in the Application layer, where
the domain model and the current user's identity are both available.

## Why authorization belongs here (not in the API layer)

The API layer only knows about HTTP verbs and routes. Business authorization
rules — "can this user modify this product?", "can a WarehouseStaff role
create a category?" — require access to the domain model. That context is
only available in the Application layer.

## Planned contents

```
Authorization/
├── Permissions.cs              ← static class: all permission constants
├── Roles.cs                    ← static class: role name constants matching UserRole enum
├── IAuthorizationService.cs    ← Application-layer authorization abstraction
└── Handlers/
    ├── ProductOwnershipHandler.cs   ← can this user modify this product?
    └── AdminOnlyHandler.cs          ← is the current user an Admin?
```

## Permission constants (planned)

```csharp
public static class Permissions
{
    public static class Products
    {
        public const string View   = "products.view";
        public const string Create = "products.create";
        public const string Update = "products.update";
        public const string Delete = "products.delete";
        public const string StockIn  = "products.stockin";
        public const string StockOut = "products.stockout";
    }
    public static class Users  { ... }
    public static class Reports { ... }
}
```

## Integration with handlers

Handlers call `IAuthorizationService.AuthorizeAsync(permission)` after loading
the resource and before mutating it. If authorization fails, the handler throws
`ForbiddenException` (from `Exceptions/`).

## What does NOT belong here

- JWT token generation → Infrastructure
- Claims extraction from `HttpContext` → API (`ICurrentUserService` implementation)
- Role assignments → User management commands in `Features/Users/`
