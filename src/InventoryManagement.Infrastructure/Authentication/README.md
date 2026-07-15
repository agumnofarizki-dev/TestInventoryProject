# Authentication Architecture

## Overview

This document explains the authentication system's design, the reasoning behind
`ITokenService`, and how the architecture is structured to support future
evolution toward OAuth 2.0 / OpenID Connect without breaking changes.

---

## Token Service Abstraction

### Before: `IJwtTokenGenerator`

```
Application layer
  └── IJwtTokenGenerator          ← leaked "JWT" into the abstraction name
        └── string GenerateToken(ApplicationUser, roles)  ← raw string return
```

The old interface had two problems:

1. **Leaked implementation detail.** The name `IJwtTokenGenerator` meant the
   Application layer implicitly knew that tokens were JWTs. Switching to PASETO
   or opaque tokens would have required renaming the interface and updating every
   caller.

2. **Returned raw strings.** Callers had to separately compute the expiry
   (`now.AddMinutes(opts.ExpiryMinutes)`) using `IOptions<JwtOptions>` — a
   second infrastructure detail in the Application layer.

### After: `ITokenService`

```
Application layer
  └── ITokenService               ← implementation-agnostic name
        ├── GenerateAccessTokenAsync(user, roles) → TokenResult
        ├── GenerateRefreshToken()                → string
        └── ValidateRefreshTokenAsync(token)      → bool
```

`ITokenService` exposes only what the Application layer needs to know: that
tokens exist, can be generated, and can be validated — without revealing whether
they are JWTs, PASETO tokens, or opaque values.

---

## Dependency Flow

```
Domain
  └── ApplicationUser  (no auth dependencies)

Application
  ├── ITokenService              (interface — no JWT libraries)
  ├── TokenResult                (return model)
  ├── RefreshTokenResult         (future use)
  ├── AuthenticatedUser          (future use)
  └── Handlers
        ├── LoginHandler         (→ ITokenService, IIdentityService)
        └── RefreshTokenHandler  (→ ITokenService, IIdentityService)

Infrastructure
  └── JwtTokenService : ITokenService
        ├── System.IdentityModel.Tokens.Jwt
        └── Microsoft.IdentityModel.Tokens

API
  └── AuthController             (→ ISender via MediatR, never touches ITokenService)
```

The Application layer has **zero** references to `System.IdentityModel.Tokens.Jwt`
or `Microsoft.IdentityModel.Tokens`. All JWT-specific code lives in
`Infrastructure/Authentication/JwtTokenService.cs`.

---

## Strongly-Typed Models

| Model                 | Purpose                                                         |
|-----------------------|-----------------------------------------------------------------|
| `TokenResult`         | Result of `GenerateAccessTokenAsync` — token + type + expiry   |
| `RefreshTokenResult`  | Future: full refresh cycle result (access + refresh + expiries)|
| `AuthenticatedUser`   | Future: claims-only user model for token issuance without DB   |

Returning `TokenResult` instead of a raw `string` means:

- Callers never compute expiry independently — the service is the single source
  of truth for timing.
- Adding fields (e.g., `IssuedAt`, `Scopes`) is a non-breaking change.
- Tests can assert against a structured object rather than parsing a JWT string.

---

## JWT Configuration (Options Pattern)

All JWT settings are bound from `appsettings.json` via `JwtOptions`:

```json
"JwtSettings": {
  "Secret":               "<min-32-char HMAC key>",
  "Issuer":               "InventoryManagement",
  "Audience":             "InventoryManagement",
  "ExpiryMinutes":        60,
  "RefreshTokenExpiryDays": 7
}
```

No values are hardcoded. Secrets should be injected via environment variables
or a secrets manager (Azure Key Vault, AWS Secrets Manager) in production.

---

## Token Lifecycle

```
Login
  └── ITokenService.GenerateAccessTokenAsync(user, roles)
        → TokenResult { AccessToken, TokenType, ExpiresAt }
  └── ITokenService.GenerateRefreshToken()
        → opaque Base64 string (512 bits of entropy)
  └── ApplicationUser.AddRefreshToken(value, expiry, ...)
        → stored in RefreshTokens table

API call
  └── Bearer <AccessToken>  →  JWT middleware validates signature + expiry
  └── ICurrentUser reads claims  →  handler uses ICurrentUser.UserId etc.

Token refresh (before AccessToken expires)
  └── RefreshTokenHandler validates refresh token (DB lookup)
  └── ApplicationUser.RotateRefreshToken(old, new, ...)
        → old token revoked; new token returned
  └── ITokenService.GenerateAccessTokenAsync(user, roles)
        → new TokenResult

Logout
  └── LogoutHandler revokes refresh token via ApplicationUser.RevokeRefreshToken
  └── AccessToken is NOT invalidated — it expires naturally (max 60 min)

Replay attack
  └── RotateRefreshToken detects revoked token → revokes entire token family
  └── User must re-authenticate
```

---

## Why `ITokenService` Is a Better Abstraction

| Concern                        | `IJwtTokenGenerator`       | `ITokenService`                   |
|--------------------------------|----------------------------|-----------------------------------|
| Implementation detail in name  | Yes (`Jwt`)                | No                                |
| Return type                    | `string`                   | `TokenResult` (structured)        |
| Expiry ownership               | Caller computes it         | Service owns it                   |
| Refresh token generation       | RandomNumberGenerator (handler) | `GenerateRefreshToken()` method |
| Async-ready                    | No (sync)                  | Yes (`Task<TokenResult>`)         |
| Extensible to PASETO / opaque  | Requires renaming + callers | Change only `JwtTokenService`    |

---

## Future Extensibility

The following improvements can be made **without changing any handler or
Application-layer code**:

### 1. PASETO / Opaque tokens
Replace `JwtTokenService` with `PasetoTokenService : ITokenService` and update
the DI registration. No handler changes needed.

### 2. OAuth 2.0 / OIDC token introspection
Implement `ITokenService.ValidateRefreshTokenAsync` to call an introspection
endpoint instead of checking the local database. Handlers already call this
method for future use.

### 3. JWKS (rotating keys)
Update `JwtTokenService` to fetch signing keys from a remote JWKS endpoint
asynchronously. Because `GenerateAccessTokenAsync` is already `async`, no
interface change is required.

### 4. Claims-only token issuance
Use `AuthenticatedUser` (already declared) as an overload of
`GenerateAccessTokenAsync` to issue tokens from cached claims without a
database round-trip during the token-refresh path.

### 5. Token revocation list (short-lived JWTs)
Add a `ITokenRevocationStore` (Application interface) and inject it into
`JwtTokenService`. The access token `jti` claim is already embedded for
per-token revocation without database schema changes.

---

## Files Created / Modified

### Created

| File | Purpose |
|------|---------|
| `Application/Common/Authentication/ITokenService.cs` | New abstraction |
| `Application/Common/Authentication/TokenResult.cs` | Access token model |
| `Application/Common/Authentication/RefreshTokenResult.cs` | Refresh model (future) |
| `Application/Common/Authentication/AuthenticatedUser.cs` | Claims model (future) |
| `Infrastructure/Authentication/JwtTokenService.cs` | JWT implementation |

### Modified

| File | Change |
|------|--------|
| `Login/LoginHandler.cs` | `IJwtTokenGenerator` → `ITokenService` |
| `RefreshToken/RefreshTokenHandler.cs` | `IJwtTokenGenerator` → `ITokenService` |
| `Infrastructure/JwtAuthenticationExtensions.cs` | Registers `ITokenService` |
| `LoginHandlerTests.cs` | Mocks `ITokenService` instead of `IJwtTokenGenerator` |

### Deleted

| File | Reason |
|------|--------|
| `Application/Common/Authentication/IJwtTokenGenerator.cs` | Replaced by `ITokenService` |
| `Infrastructure/Authentication/JwtTokenGenerator.cs` | Replaced by `JwtTokenService` |
