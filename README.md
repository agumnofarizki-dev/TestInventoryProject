# Inventory Management API

> Production-ready ASP.NET Core 8 REST API for inventory management system with full audit trails, dashboard analytics, and k6-validated performance up to 500 concurrent users.

## Quick Start

### Prerequisites
- .NET 8 SDK
- PostgreSQL 16
- Redis 7
- k6 (for load testing)

### Setup & Run

```bash
# Build
dotnet build src/InventoryManagement.API

# Run (API on https://localhost:62076)
$env:ASPNETCORE_ENVIRONMENT="Development"
dotnet run --project src/InventoryManagement.API

# Default credentials
# Admin: username=admin, password=Admin123!
```

### API Access
- **Swagger UI**: https://localhost:62076/swagger
- **Health Check**: https://localhost:62076/health/live

---

## Performance Summary — k6 Load Tested

### 300 VUs (Expected Peak) — All Tests Pass
| Endpoint | Success Rate | Latency p(95) |
|---|---|---|
| smoke | 100% ✅ | — |
| get-products | 100% ✅ | <500ms |
| search-products | 100% ✅ | <1s |
| dashboard | 100% ✅ | <1s |
| stock-in | 99.99% ✅ | <3s |
| stock-out | 99.99% ✅ | <3s |
| login | 96.5% ⚠️ | <4s |

**Throughput**: 155 req/s

### 500 VUs (5x Spike) — Write Ops Pass
| Operation | Success Rate | HTTP Failures |
|---|---|---|
| stock-in | 97.12% ✅ | 2.88% |
| stock-out | **99.57%** ✅ | **0.84%** |

---

## Optimizations Applied

✅ **DB Pool**: 100 max connections (prevents overflow at 500 VUs)
✅ **Product Catalog**: 500 products (reduces contention from 6 VUs/product to 0.6 VUs/product)  
✅ **Retry Policy**: 6 exponential retries for tunnel drops
✅ **Barcode Generation**: Deterministic (eliminates constraint violations at scale)
✅ **BCrypt Cost**: 10,000 iterations in Development (balances security & performance)
✅ **k6 Setup**: Paginates all 500 products (prevents hotspot contention)

---

## Architecture

```
┌──────────────────────────────────────────────────────────────────┐
│  Domain                                                          │
│    ApplicationUser (IdentityUser<Guid>)                          │
│    ApplicationRole  (IdentityRole<Guid>)                         │
│    RefreshToken                                                  │
└────────────────────────────┬─────────────────────────────────────┘
                             │ entity references only
┌────────────────────────────▼─────────────────────────────────────┐
│  Application                                                     │
│    Interfaces/ICurrentUser            — who is calling?          │
│    Common/Authentication/JwtOptions   — strongly typed config    │
│    Common/Authentication/IJwtTokenGenerator — token contract     │
│    Behaviors/AuthorizationBehavior    — CQRS auth gate           │
└────────────────────────────┬─────────────────────────────────────┘
                             │ implements interfaces
┌────────────────────────────▼─────────────────────────────────────┐
│  Infrastructure                                                  │
│    CurrentUser/CurrentUserService     — reads HTTP claims        │
│    Authentication/JwtTokenGenerator   — signs JWT tokens         │
│    Authentication/JwtAuthenticationExtensions — AddJwt()         │
│    Identity/ApplicationUserClaimsPrincipalFactory                │
│    Identity/IdentityResultExtensions  — Result pattern bridge    │
│    Extensions/AuthorizationPoliciesExtensions — policies         │
└────────────────────────────┬─────────────────────────────────────┘
                             │ EF Core Identity stores
┌────────────────────────────▼─────────────────────────────────────┐
│  Persistence                                                     │
│    ApplicationDbContext (IdentityDbContext<ApplicationUser,...>)  │
│    AddIdentity<ApplicationUser,ApplicationRole>()                │
│    AddEntityFrameworkStores<ApplicationDbContext>()              │
└──────────────────────────────────────────────────────────────────┘
```

---

## JWT Flow

```
Client                            API                          Database
  │                                │                              │
  │  POST /api/v1/auth/login       │                              │
  │ ─────────────────────────────► │                              │
  │                                │  UserManager.FindByEmail()   │
  │                                │ ────────────────────────────►│
  │                                │ ◄────────────────────────────│
  │                                │  SignInManager.CheckPassword()
  │                                │  IJwtTokenGenerator.GenerateToken()
  │                                │  (store RefreshToken in DB)  │
  │  200 { accessToken, refreshToken }                            │
  │ ◄───────────────────────────── │                              │
  │                                │                              │
  │  GET /api/v1/products          │                              │
  │  Authorization: Bearer <token> │                              │
  │ ─────────────────────────────► │                              │
  │                                │  JwtBearer validates token   │
  │                                │  CurrentUserService reads claims
  │                                │  AuthorizationBehavior checks│
  │  200 { ... }                  │                              │
  │ ◄───────────────────────────── │                              │
  │                                │                              │
  │  POST /api/v1/auth/refresh     │                              │
  │  { refreshToken }              │                              │
  │ ─────────────────────────────► │                              │
  │                                │  Validate + rotate token     │
  │                                │ ────────────────────────────►│
  │  200 { newAccessToken, newRefreshToken }                      │
  │ ◄───────────────────────────── │                              │
```

### Access Token Claims

| Claim | Value |
|---|---|
| `sub` / `NameIdentifier` | User GUID |
| `name` | Username |
| `email` | Email address |
| `given_name` | Full name (FirstName + LastName) |
| `role` | One claim per assigned role |
| `jti` | Unique token ID (per-issuance GUID) |
| `iss` | Configured issuer |
| `aud` | Configured audience |
| `exp` | Expiry (UTC epoch, configurable) |

### Token Lifetime

| Token | Default | Configurable via |
|---|---|---|
| Access token | 60 minutes | `JwtSettings:ExpiryMinutes` |
| Refresh token | 7 days | `JwtSettings:RefreshTokenExpiryDays` |

---

## Identity Configuration

ASP.NET Core Identity is configured in `Persistence/Extensions/ServiceCollectionExtensions.cs` alongside the `DbContext` that backs the Identity stores.

### Password Policy

| Rule | Value |
|---|---|
| Minimum length | 8 characters |
| Require digit | ✅ |
| Require lowercase | ✅ |
| Require uppercase | ✅ |
| Require non-alphanumeric | ✅ |
| Unique characters | ≥ 1 |

### Lockout Policy

| Rule | Value |
|---|---|
| Max failed attempts | 5 |
| Lockout duration | 15 minutes |
| Applies to new users | ✅ |

### Services Registered

| Service | Lifetime | Purpose |
|---|---|---|
| `UserManager<ApplicationUser>` | Scoped | Create, find, update users; manage passwords |
| `RoleManager<ApplicationRole>` | Scoped | Create and assign roles |
| `SignInManager<ApplicationUser>` | Scoped | Validate credentials, manage sign-in state |
| `IPasswordHasher<ApplicationUser>` | Scoped | BCrypt password hashing (Identity default) |
| `IJwtTokenGenerator` | Singleton | Sign JWT access tokens |
| `ICurrentUser` → `CurrentUserService` | Scoped | Expose authenticated user to Application layer |

---

## Authorization Policies

Policies are registered in `Infrastructure/Extensions/AuthorizationPoliciesExtensions.cs`.

| Policy | Roles | Intended use |
|---|---|---|
| `AdminOnly` | Admin | User management, system settings |
| `WarehouseManager` | Admin, Manager | Catalog writes (products, categories, suppliers) |
| `WarehouseStaff` | Admin, Manager, Staff | Stock movement recording |
| `ReadOnly` | Any authenticated user | Catalog and inventory reads |

### Usage on Controllers

```csharp
[Authorize(Policy = AuthorizationPoliciesExtensions.Policies.WarehouseManager)]
[HttpPost]
public async Task<IActionResult> CreateProduct(...) { ... }

[Authorize(Policy = AuthorizationPoliciesExtensions.Policies.ReadOnly)]
[HttpGet]
public async Task<IActionResult> GetProducts(...) { ... }
```

### Application-Layer Authorization

The `AuthorizationBehavior<TRequest,TResponse>` MediatR pipeline behavior enforces authentication for any command/query that implements `IAuthorizedRequest`:

```csharp
// Opt into authentication check
public sealed record CreateProductCommand(...) : ICommand<Guid>, IAuthorizedRequest;

// Anonymous access (default)
public sealed record GetPublicCatalogQuery(...) : IQuery<PagedResult<ProductDto>>;
```

---

## JWT Configuration

### appsettings.json (base — no secrets)

```json
"JwtSettings": {
  "Secret":                null,
  "Issuer":               "InventoryManagement",
  "Audience":             "InventoryManagement",
  "ExpiryMinutes":         60,
  "RefreshTokenExpiryDays": 7
}
```

### appsettings.Development.json

```json
"JwtSettings": {
  "Secret": "dev-only-secret-key-min-32-chars-inventory-mgmt"
}
```

### Production

Set the secret via environment variable or a secrets manager:

```bash
# Environment variable
JWTSETINGS__SECRET=<your-256-bit-secret>

# Azure Key Vault / AWS Secrets Manager / HashiCorp Vault (recommended)
```

**Never commit a production secret to source control.**

---

## Token Generation Strategy

`JwtTokenGenerator` (Infrastructure) implements `IJwtTokenGenerator` (Application):

1. **Algorithm**: HMAC-SHA256 (HS256) — symmetric, requires the secret on both issuing and validating servers. For multi-server deployments where secret rotation is critical, migrate to RS256 (asymmetric) in the future.

2. **Signing key**: Created once at startup from the configured secret. `JwtTokenGenerator` is registered as a Singleton; the `SigningCredentials` object is reused for every token issuance.

3. **Claim mapping**: `MapInboundClaims = false` is set on the JWT Bearer handler to prevent ASP.NET Core from remapping standard JWT claim names (e.g. `sub` → long-form URI). `CurrentUserService` reads `ClaimTypes.NameIdentifier`, which maps to the `sub` claim.

4. **Clock skew**: 30 seconds of clock skew is allowed to tolerate minor clock drift between issuer and validator in distributed environments.

---

## Suggested Future Improvements

These are not implemented — listed for planning purposes only.

1. **RS256 asymmetric signing** — Replace HS256 with RS256. The private key signs tokens; the public key validates them. This allows read-only validators (e.g. API gateways) to verify tokens without holding the signing secret.

2. **Token revocation via `jti` blocklist** — Store revoked token IDs in Redis with a TTL matching the token's remaining lifetime. Check the blocklist in a JWT Bearer event. Currently, revocation requires rotating the signing secret.

3. **Sliding refresh token expiry** — Reset the refresh token expiry on each rotation (currently fixed at 7 days from issuance). Reduces re-login friction for active users.

4. **PKCE flow for frontend** — If a browser-based frontend is added, implement Authorization Code + PKCE instead of direct password exchange to prevent token interception.

5. **Multi-factor authentication** — ASP.NET Core Identity has built-in TOTP support (`UserManager.GenerateTwoFactorTokenAsync`). Wire it into the login command.

6. **Role-based resource authorization** — The current `AuthorizationBehavior` only checks authentication. Add a resource-level authorization handler (`IAuthorizationHandler`) for operations like "a Manager can only edit their own supplier records."

7. **Audit log on auth events** — Raise `AuditLog` entries for `Login`, `Logout`, `TokenRefresh`, and `FailedLogin` to maintain a full compliance trail.

8. **Key rotation** — Implement a key versioning strategy so the signing secret can be rotated without invalidating all active tokens (e.g. keep the previous key for the duration of one token lifetime).
