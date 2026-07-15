# Authentication Architecture

## Overview

This document describes the production-ready authentication architecture for the Inventory Management system. The central design principle is **strict layer isolation**: the Application layer defines authentication contracts using its own types; Infrastructure provides implementations; no ASP.NET Core Identity or JWT implementation details leak into application business logic.

---

## Dependency Diagram

```
┌──────────────────────────────────────────────────────────────┐
│                        API Layer                             │
│  Controllers → MediatR → [Command/Query handlers]            │
│  JwtAuthenticationExtensions (registers JwtTokenService)     │
│  AuthorizationPoliciesExtensions (registers policies)        │
└─────────────────────────┬────────────────────────────────────┘
                          │ references
                          ▼
┌──────────────────────────────────────────────────────────────┐
│                    Application Layer                         │
│                                                              │
│  Contracts (no concrete types)                               │
│  ├── ITokenService          ← interface (no JWT/Identity)    │
│  ├── IIdentityService       ← interface (no Identity)        │
│  └── IApplicationDbContext  ← interface (no EF Core)         │
│                                                              │
│  Models (plain records)                                      │
│  ├── AuthenticatedUser      ← UserId, UserName, Email,       │
│  │                             FullName, Roles               │
│  ├── AuthenticationResult   ← AccessToken, RefreshToken,     │
│  │                             TokenType, ExpiresAt,         │
│  │                             RefreshTokenExpiresAt, User   │
│  └── TokenValidationResult  ← IsValid, UserId?, Reason?      │
│                                                              │
│  Handlers (map domain → auth models, then call services)     │
│  ├── LoginHandler           → ApplicationUser→AuthenticatedUser│
│  └── RefreshTokenHandler    → ApplicationUser→AuthenticatedUser│
└──────────┬───────────────────────────────────────────────────┘
           │ implements ITokenService            │ implements IIdentityService
           ▼                                     ▼
┌─────────────────────────┐   ┌──────────────────────────────────┐
│   Infrastructure Layer   │   │        Persistence Layer          │
│                          │   │                                   │
│  JwtTokenService         │   │  IdentityService                  │
│  ├── AuthenticateAsync() │   │  ├── FindUserAsync()              │
│  │   - generates JWT     │   │  ├── CheckPasswordAsync()         │
│  │   - generates refresh │   │  ├── GetRolesAsync()              │
│  │   - returns Result    │   │  ├── IsLockedOutAsync()           │
│  └── ValidateRefreshTokenAsync()│  └── (UserManager<ApplicationUser>)│
│      - structural check  │   │                                   │
│                          │   │  ApplicationDbContext             │
│  ↓ uses:                 │   │  ├── RefreshTokens DbSet          │
│  System.IdentityModel.   │   │  └── (EF Core + Npgsql)          │
│  Tokens.Jwt (7.1.2)      │   │                                   │
│  Microsoft.IdentityModel.│   │  ApplicationUser (Identity entity)│
│  Tokens (8.14.0)         │   │  ├── AddRefreshToken()           │
└─────────────────────────┘   │  ├── RecordLogin()                │
                               │  └── RotateRefreshToken()        │
                               └──────────────────────────────────┘
```

**Key rule**: arrows point inward only. `Infrastructure` and `Persistence` depend on `Application`; `Application` never depends on them.

---

## Why `AuthenticatedUser` Exists

`ApplicationUser` is an ASP.NET Core Identity entity that lives in `Persistence`. If `ITokenService` accepted `ApplicationUser` directly, the Application layer would need to reference `Persistence`, creating an **upward dependency** that violates Clean Architecture.

`AuthenticatedUser` is a plain C# record containing only the data the token service needs:

```csharp
public sealed record AuthenticatedUser(
    Guid                  UserId,
    string                UserName,
    string                Email,
    string                FullName,
    IReadOnlyList<string> Roles);
```

Handlers perform the explicit mapping at the boundary:

```csharp
var authUser = new AuthenticatedUser(
    UserId:   user.Id,
    UserName: user.UserName ?? string.Empty,
    Email:    user.Email    ?? string.Empty,
    FullName: user.FullName,
    Roles:    roles);
```

This mapping is intentional and explicit — it documents which fields cross the boundary and ensures the token service remains infrastructure-agnostic.

---

## Why Application Must Not Reference `ApplicationUser`

| Concern | Consequence of coupling |
|---|---|
| Testability | Unit tests must set up full Identity infrastructure |
| Replaceability | Swapping Identity for Keycloak/Auth0 requires rewriting handlers |
| Dependency direction | Application → Persistence violates layered architecture |
| Token portability | JWT generation becomes tied to EF entity lifecycle |

By using `AuthenticatedUser`, the token service can be replaced with an OAuth2 provider, a cloud issuer, or any other mechanism without touching Application handlers.

---

## Why `ITokenService` Is Preferred Over `IJwtTokenGenerator`

`IJwtTokenGenerator` implies a specific implementation detail (JWT). `ITokenService` is a semantic contract:

- **`AuthenticateAsync`** — "Given a verified user, issue an authentication credential"
- **`ValidateRefreshTokenAsync`** — "Determine whether this credential can be refreshed"

An OAuth2 implementation, a PASETO-based implementation, or a cloud STS can satisfy the same interface without callers knowing the difference.

---

## Token Lifecycle

```
Client sends credentials
        │
        ▼
LoginHandler.Handle()
  ├── [1] FindUserAsync          → looks up ApplicationUser by username
  ├── [2] IsLockedOutAsync       → early exit if account locked
  ├── [3] CheckPasswordAsync     → validates password via Identity
  ├── [4] GetRolesAsync          → fetches role names from Identity
  ├── [5] Map ApplicationUser    → AuthenticatedUser (crosses layer boundary)
  ├── [6] ITokenService.AuthenticateAsync(authUser)
  │         ├── generates signed JWT (HS256, configurable expiry)
  │         │   Claims: sub, email, roles, jti, iat, name
  │         └── generates refresh token (64 random bytes, Base64)
  ├── [7] user.AddRefreshToken() → domain aggregate records token
  ├── [8] user.RecordLogin()     → audit trail on aggregate
  └── [9] SaveChangesAsync       → persist refresh token to DB

Returns: LoginResponse { AccessToken, RefreshToken, ExpiresAt, ... }
```

---

## Refresh Token Rotation

Refresh token rotation prevents token reuse attacks:

```
Client sends expired access token + refresh token
        │
        ▼
RefreshTokenHandler.Handle()
  ├── [1] Query DB for token with Include(user) → null = InvalidRefreshToken
  ├── [2] IsRevoked?  → REPLAY ATTACK: revoke entire family, return error
  ├── [3] IsExpired?  → return InvalidRefreshToken
  ├── [4] GetRolesAsync + Map ApplicationUser → AuthenticatedUser
  ├── [5] ITokenService.AuthenticateAsync(authUser)
  │         ├── new access token (new jti, fresh expiry)
  │         └── new refresh token (64 bytes, new expiry)
  ├── [6] user.RotateRefreshToken()
  │         ├── marks old token as Replaced
  │         └── creates new RefreshToken aggregate
  └── [7] SaveChangesAsync

Returns: RefreshTokenResponse { AccessToken, RefreshToken, ExpiresAt, ... }
```

If the client presents an **already-used** refresh token, the entire token family is revoked (all tokens for that user session), preventing an attacker from reusing a stolen token.

---

## Configuration

```json
// appsettings.json → JwtSettings section
{
  "JwtSettings": {
    "Secret": "<32+ char secret>",
    "Issuer": "InventoryManagement",
    "Audience": "InventoryManagement",
    "ExpiryMinutes": 60,
    "RefreshTokenExpiryDays": 7
  }
}
```

Bound via `JwtOptions`, registered as a Singleton. The `JwtTokenService` is registered as `ITokenService` in `JwtAuthenticationExtensions`.

---

## Authorization Policies

| Policy | Required Role | Usage |
|---|---|---|
| `AdminOnly` | Admin | User management, system config |
| `WarehouseManager` | Admin or WarehouseManager | Inventory writes |
| `WarehouseStaff` | Admin, WarehouseManager, or Staff | Warehouse operations |
| `ReadOnly` | any authenticated user | Read queries |

---

## Future OAuth2 / OpenID Connect Extension Strategy

The architecture is designed to accommodate external identity providers with minimal disruption:

### Option A: External IdP for token issuance (e.g. Azure AD, Auth0, Keycloak)

1. Replace `JwtTokenService` with an implementation that calls the IdP's token endpoint
2. `ITokenService.AuthenticateAsync` exchanges `AuthenticatedUser` for tokens from the IdP
3. `ValidateRefreshTokenAsync` validates against the IdP's JWKS endpoint
4. **Zero changes** to Application handlers — `AuthenticatedUser` mapping remains identical

### Option B: Add OpenID Connect login flow

1. Add `AddOpenIdConnect(...)` to `JwtAuthenticationExtensions`
2. Introduce a new handler (`ExternalLoginHandler`) that receives an ID token, maps claims to `AuthenticatedUser`, and calls `ITokenService.AuthenticateAsync`
3. Local password-based login remains unchanged in parallel

### Option C: Issue tokens as a local OAuth2 authorization server

1. Add OpenIddict or Duende IdentityServer as an Infrastructure implementation
2. Implement `ITokenService` to delegate to the authorization server
3. Application layer is unaware of the change

**The key enabler in all cases**: `ITokenService` takes `AuthenticatedUser` (plain data), not `ApplicationUser` (Identity entity). Any token-issuing infrastructure can be substituted.

---

## Principal .NET Architect Review

### Strengths

1. **Strict layer isolation** — `ITokenService` and `IIdentityService` carry no framework types; Application code is fully framework-agnostic.
2. **Explicit boundary mapping** — the `ApplicationUser → AuthenticatedUser` mapping in handlers is a documented, tested contract.
3. **Semantic interface** — `AuthenticateAsync` / `ValidateRefreshTokenAsync` describe intent, not implementation.
4. **Result pattern** — handlers return `Result<T>` not exceptions; error paths are first-class.
5. **Refresh token rotation** — replay attack detection with family revocation is correctly implemented in the domain aggregate.
6. **Test coverage** — `JwtTokenService` tests assert through the `ITokenService` interface using only Application-layer types.

### Remaining Weaknesses / Future Work

1. **Token validation is structural only** — `ValidateRefreshTokenAsync` checks format (Base64, length) but does not verify the token against a database or cache. The actual revocation check happens in `RefreshTokenHandler` via an EF query. Consider an in-memory blacklist (Redis) for immediate revocation without a DB round-trip.

2. **Wilson version mismatch** — `System.IdentityModel.Tokens.Jwt` 7.1.2 and `Microsoft.IdentityModel.Tokens` 8.14.0 are mixed. The JWT generation works around this by using the `JwtSecurityToken` constructor directly. Align both packages to the same major version in a future dependency update.

3. **Refresh token stored as plain Base64** — currently stored in the database as issued. Consider storing only a hash (HMAC-SHA256) to limit exposure in the event of a DB breach.

4. **No token rotation limit** — a long-lived session can rotate indefinitely. Consider adding a `GenerationCount` or `AbsoluteExpiry` to the `RefreshToken` aggregate to force re-authentication after a configurable period.

5. **`JwtOptions.Secret` in configuration** — for production, rotate the secret via a secret manager (Azure Key Vault, AWS Secrets Manager) and consider implementing key rotation with `kid` header support.

6. **No PKCE / state validation** — if an OAuth2 authorization code flow is added in the future, PKCE must be enforced for public clients.
