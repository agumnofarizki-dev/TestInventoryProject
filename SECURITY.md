# Security Architecture

> **Status**: ✅ Implemented for Development  
> **Current Dev Config**: JWT secret 32+ chars, BCrypt IterationCount=10,000, HTTPS enforced, Redis NOAUTH

This document describes the security posture of the Inventory Management API, including the implemented controls, configuration requirements, and recommendations for production deployment.

---

## Table of Contents

1. [Security Architecture Overview](#security-architecture-overview)
2. [Secret Management](#secret-management)
3. [Security Headers](#security-headers)
4. [CORS Strategy](#cors-strategy)
5. [HTTPS and Transport Security](#https-and-transport-security)
6. [Authorization Strategy](#authorization-strategy)
7. [Exception and Error Handling](#exception-and-error-handling)
8. [File Upload Security](#file-upload-security)
9. [Dependency Security](#dependency-security)
10. [Pre-production Checklist](#pre-production-checklist)

---

## Security Architecture Overview

The application is structured in layers. Security controls are applied at the HTTP boundary (API project), the application layer (MediatR pipeline), and the infrastructure layer (Redis, PostgreSQL).

```
Internet
   │
   ▼
[TLS / HSTS]          — transport security, enforced by UseHsts() + UseHttpsRedirection()
   │
[Security Headers]    — X-Content-Type-Options, X-Frame-Options, etc. (SecurityHeadersMiddleware)
   │
[CORS Policy]         — environment-specific allowed origins (CorsExtensions)
   │
[Rate Limiting]       — ASP.NET Core built-in, 6 named policies
   │
[Exception Handler]   — RFC 7807 ProblemDetails, no internal details in production
   │
[Controllers]         — thin HTTP → MediatR translation
   │
[MediatR Pipeline]    — UnhandledExceptionBehavior → Telemetry → Metrics → Logging
                         → Performance → Authorization → Validation → Caching → Handler
   │
[Infrastructure]      — PostgreSQL (EF Core), Redis (StackExchange.Redis)
```

---

## Secret Management

### What constitutes a secret

The following values are secrets and **must never be committed to source control**:

| Secret | Configuration key | Environment variable |
|--------|------------------|---------------------|
| PostgreSQL password | `ConnectionStrings:DefaultConnection` | `ConnectionStrings__DefaultConnection` |
| Redis password (if any) | `Redis:ConnectionString` | `Redis__ConnectionString` |
| JWT signing key | `JwtSettings:Secret` | `JwtSettings__Secret` |
| OTLP exporter API key (if any) | `Observability:OtlpHeaders` | `Observability__OtlpHeaders` |

> **Note on environment variable naming**: ASP.NET Core maps the `:` separator in configuration keys to `__` (double underscore) in environment variable names. For example, `ConnectionStrings:DefaultConnection` becomes the environment variable `ConnectionStrings__DefaultConnection`.

### Local development

For local development, use the [.NET Secret Manager](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets):

```shell
dotnet user-secrets init --project src/InventoryManagement.API
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Database=inventory_dev;Username=postgres;Password=<your-local-password>"
dotnet user-secrets set "JwtSettings:Secret" "<minimum-32-character-signing-key>"
```

User secrets are stored in the OS user profile, outside the repository. They are merged into configuration at runtime in Development only and are never included in the build output.

**Docker Compose**: the `appsettings.Development.json` file contains non-secret development defaults (localhost addresses, logging overrides). Credentials for the local Docker-composed PostgreSQL container are intentionally set to `postgres/postgres` as they are disposable local-only credentials; these are overridden in staging and production.

### Azure

Use **Azure Key Vault** with the [Azure Key Vault configuration provider](https://learn.microsoft.com/en-us/aspnet/core/security/key-vault-configuration):

```csharp
// Program.cs
if (!builder.Environment.IsDevelopment())
{
    builder.Configuration.AddAzureKeyVault(
        new Uri($"https://{keyVaultName}.vault.azure.net/"),
        new DefaultAzureCredential());
}
```

Use **Managed Identity** (not client secrets) to authenticate from Azure services (App Service, Container Apps, AKS). Map Key Vault secret names to configuration keys using `--` as the separator (`ConnectionStrings--DefaultConnection`).

### AWS

Use **AWS Secrets Manager** with the [AWS Secrets Manager configuration provider](https://docs.aws.amazon.com/secretsmanager/latest/userguide/integrating_how-services-use-secrets_dotnet-sdk.html):

```csharp
builder.Configuration.AddSecretsManager(region: RegionEndpoint.EUWest1, configurator: options =>
{
    options.SecretFilter = entry => entry.Name.StartsWith("InventoryManagement/");
    options.KeyGenerator = (entry, key) => key.Replace("InventoryManagement/", "").Replace("/", ":");
});
```

Use **IAM Roles for Service Accounts (IRSA)** on EKS or **instance profiles** on EC2/ECS — avoid long-lived access keys.

### What is already safe

- No secrets are hardcoded in application source code.
- `appsettings.json` contains non-secret configuration defaults only.
- `appsettings.*.json` files may contain non-sensitive defaults and are tracked by git.
- The `JwtSettings:Secret` key defaults to `null`; the application will fail to start if it is not supplied (once JWT middleware is implemented).

---

## Security Headers

The `SecurityHeadersMiddleware` (registered via `app.UseSecurityHeaders()`) adds the following headers to every HTTP response:

| Header | Value | Rationale |
|--------|-------|-----------|
| `X-Content-Type-Options` | `nosniff` | Prevents MIME-type sniffing of response bodies |
| `X-Frame-Options` | `DENY` | Prevents clickjacking via `<iframe>` embedding |
| `Referrer-Policy` | `strict-origin-when-cross-origin` | Limits URL leakage via the `Referer` header |
| `X-Permitted-Cross-Domain-Policies` | `none` | Disallows Flash/Silverlight cross-domain files |
| `Permissions-Policy` | `geolocation=(), camera=(), microphone=(), payment=(), usb=()` | Disables browser features not used by the API |

The `Strict-Transport-Security` (HSTS) header is set by `app.UseHsts()` (production only); see [HTTPS and Transport Security](#https-and-transport-security).

The **`Server` header** (which would otherwise advertise `Kestrel`) is suppressed in `Program.cs`:

```csharp
builder.WebHost.ConfigureKestrel(kestrel => kestrel.AddServerHeader = false);
```

### Headers deliberately omitted

| Header | Reason omitted |
|--------|---------------|
| `X-XSS-Protection` | Deprecated. Enabling it can introduce vulnerabilities in older browsers. |
| `Content-Security-Policy` | A blanket API-level CSP adds marginal value for JSON endpoints and risks breaking legitimate clients. Add per-page if Swagger UI requires it. |
| `Cache-Control: no-store` | Set per-endpoint. Globally disabling caching would break legitimate caching of public catalogue endpoints. |

---

## CORS Strategy

CORS is configured via `CorsExtensions.AddCorsExtension(services, configuration, environment)` and applied globally via `app.UseCors(CorsExtensions.PolicyName)`.

### Policy configuration

| Setting | Development | Production |
|---------|-------------|------------|
| Allowed origins | localhost SPA development ports (3000, 5173, 4200) | `Cors:AllowedOrigins` array from configuration |
| Allowed methods | `GET, POST, PUT, PATCH, DELETE, OPTIONS` | Same |
| Allowed headers | `Content-Type, Authorization, X-Correlation-ID, Accept` | Same |
| Exposed headers | `X-Correlation-ID` | Same |
| Credentials | `false` (Bearer tokens via `Authorization` header) | Same |
| Wildcard (`*`) origins | Never | Never |

### Production deployment

Set allowed origins via environment variables:

```shell
Cors__AllowedOrigins__0=https://inventory.yourdomain.com
Cors__AllowedOrigins__1=https://admin.yourdomain.com
```

> **If no origins are configured in production**, the policy emits no `Access-Control-Allow-Origin` header, which means all cross-origin browser requests are rejected. This is the safe default — do NOT call `AllowAnyOrigin()` in production.

### Credential-bearing requests

The API currently uses JWT Bearer tokens (sent in the `Authorization` header). Setting `Cors:AllowCredentials: true` is only required if cookie-based session auth is introduced in the future. If enabled, ensure no wildcard origins are configured (the CORS spec forbids combining `AllowAnyOrigin()` with `AllowCredentials()`).

---

## HTTPS and Transport Security

| Middleware | Environment | Behaviour |
|-----------|-------------|-----------|
| `UseHttpsRedirection()` | All | Redirects HTTP → HTTPS with 307 |
| `UseHsts()` | Production only | Sets `Strict-Transport-Security: max-age=31536000; includeSubDomains` |

HSTS is deliberately skipped in Development to avoid pinning the dev certificate, which would cause certificate errors after `dotnet dev-certs https --clean`.

**HSTS settings** (configurable via `services.AddHsts()`):
- `MaxAge`: 365 days (31,536,000 seconds)
- `IncludeSubDomains`: `true`
- `Preload`: `false` — do not add to the preload list until the domain lifecycle is confirmed stable; preload submission is effectively irreversible.

---

## Authorization Strategy

### Current state (authentication not yet implemented)

Authentication and authorization infrastructure is scaffolded but not yet connected at the HTTP layer. The current state is:

| Layer | State |
|-------|-------|
| HTTP (`[Authorize]` attribute) | **Not yet applied** — all endpoints are publicly accessible at the HTTP layer |
| Application (MediatR `AuthorizationBehavior`) | Implemented — opt-in via `IAuthorizedRequest`; however, `ICurrentUser` is a placeholder that throws `NotImplementedException` |
| JWT middleware | Planned — see `Infrastructure/Authentication/README.cs` |

> **⚠️ All API endpoints are currently unauthenticated.** This is acceptable during development but must be resolved before production deployment.

### Endpoint authorization matrix (planned)

Once JWT middleware is implemented, the following authorization matrix should be applied:

| Controller | Endpoint | Minimum role | Notes |
|-----------|----------|-------------|-------|
| `ProductsController` | `GET /products` | Authenticated | Public catalogue — consider `[AllowAnonymous]` |
| `ProductsController` | `POST /products` | `Inventory.Write` | Mutating |
| `ProductsController` | `PUT /products/{id}` | `Inventory.Write` | Mutating |
| `ProductsController` | `DELETE /products/{id}` | `Admin` | Destructive |
| `CategoriesController` | `GET /categories` | Authenticated | Reference data |
| `CategoriesController` | `POST/PUT/DELETE` | `Admin` | Reference data mutation |
| `DashboardController` | `GET /dashboard/*` | Authenticated | Reporting |
| `ReportsController` | `GET /reports/*` | `Reports.Read` | Reporting |
| `InventoryController` | `POST /stock-in`, `POST /stock-out` | `Inventory.Write` | Mutating |
| `/health/*` | All | None | Infrastructure probes |

### Recommendations

1. Apply `[Authorize]` at the **controller level** as the default. Override with `[AllowAnonymous]` for specific endpoints (e.g. health checks, public catalogue).
2. Use **policy-based authorization** rather than role strings directly on attributes, so business rules can change without touching controller code.
3. Add `[Authorize(Policy = "RequireInventoryWrite")]` for mutating endpoints.
4. **Admin-only endpoints** (category management, user management, system settings) should require a dedicated `Admin` role, not just authentication.
5. Health check endpoints (`/health/*`) are already rate-limited with the `Internal` policy and do not need authentication, but should be placed behind an internal network boundary in production.

---

## Exception and Error Handling

### What clients receive

All exceptions are translated to [RFC 7807](https://www.rfc-editor.org/rfc/rfc7807) `application/problem+json` responses by `ExceptionHandlingMiddleware`:

```json
{
  "type":     "https://httpstatuses.io/422",
  "title":    "Validation Failed",
  "status":   422,
  "detail":   "One or more validation failures occurred.",
  "instance": "/api/v1/products",
  "traceId":  "0HMXXXXXX:00000001",
  "errors": { "Name": ["Name is required."] }
}
```

### What clients never receive in production

| Sensitive data | Prevention mechanism |
|---------------|---------------------|
| Stack traces | 500 `detail` is replaced with a generic message in non-Development environments |
| Internal exception messages (connection strings, file paths) | Same — `ResolveDetail()` hides the exception message for 500s |
| Exception type names | Not included in `ProblemDetails` extensions |
| ASP.NET Core developer exception details | Stripped via `CustomizeProblemDetails` (`exceptionDetails` and `exception` keys removed) |
| Database error messages | Caught by application-layer handlers; never propagate to the HTTP layer |

### Developer environment

In `Development` the full exception message is included in `detail` for 500 responses. This is intentional to aid debugging. Stack traces are still not surfaced (they would require `UseDeveloperExceptionPage()` which is not called).

---

## File Upload Security

File upload (product images) is **not yet implemented**. The infrastructure placeholder is at `Infrastructure/Files/README.cs`.

When implementing file upload, apply the following controls:

### Validation

| Control | Recommendation |
|---------|---------------|
| **Extension allowlist** | Use an explicit allowlist (`jpg`, `jpeg`, `png`, `webp`). Never use a denylist. |
| **MIME type validation** | Read the first bytes of the stream and check the magic number, not just the `Content-Type` header or file extension. |
| **File size limit** | Configure at both the Kestrel layer (`options.Limits.MaxRequestBodySize`) and the application layer. Recommended maximum: 10 MB per image, 5 images per product. |
| **Filename sanitisation** | Generate a random GUID-based filename server-side. Never trust or use the client-provided filename for storage. |

### Storage

| Control | Recommendation |
|---------|---------------|
| **Store outside webroot** | Never store uploads in `wwwroot` or any path that can be served directly. |
| **Blob storage** | Prefer Azure Blob Storage, AWS S3, or equivalent. Local disk storage is suitable only for development. |
| **Content-Disposition** | Serve files with `Content-Disposition: attachment; filename="safe-name.jpg"` to prevent browser execution. |
| **Antivirus scanning** | Scan uploaded content before making it accessible. Use Windows Defender via COM or a cloud scanning API. |
| **Path traversal** | Never construct file paths from user input. Use the server-assigned GUID name only. |

### Example ASP.NET Core configuration

```csharp
// In Program.cs / Kestrel config
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 10 * 1024 * 1024; // 10 MB
});

// In controller action
[RequestSizeLimit(10 * 1024 * 1024)]
[HttpPost("{id}/images")]
public async Task<IActionResult> UploadImage(Guid id, IFormFile file, ...)
{
    // Validate extension
    var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };
    var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
    if (!allowedExtensions.Contains(ext)) return BadRequest();

    // Validate MIME magic number (not Content-Type header)
    await using var stream = file.OpenReadStream();
    if (!IsValidImage(stream)) return BadRequest();

    // Generate server-side name
    var storageName = $"{Guid.NewGuid()}{ext}";
    // ... store to blob storage
}
```

---

## Dependency Security

### NuGet packages — current state

| Package | Version | Assessment |
|---------|---------|-----------|
| `Swashbuckle.AspNetCore` | 6.9.0 | Current in 6.x line |
| `Asp.Versioning.Mvc` | 8.1.0 | Current |
| `AspNetCore.HealthChecks.NpgSql` | 8.0.2 | Aligned with .NET 8 |
| `AspNetCore.HealthChecks.Redis` | 9.0.0 | Version mismatch vs. 8.x ecosystem — monitor for breaking changes |
| `OpenTelemetry.*` | 1.16.0 | Current stable |
| `Serilog.AspNetCore` | 8.0.3 | Current |
| `Microsoft.AspNetCore.Http.Abstractions` (Infrastructure) | 2.2.0 | ⚠️ This is a .NET Core 2.2-era version. In .NET 8 SDK projects, ASP.NET Core types come from the shared framework. Consider removing the explicit reference or upgrading to the framework-included version to avoid potential type-loading ambiguity. |

### Recommendations

1. **Enable Dependabot or Renovate Bot** on the repository to receive automated pull requests for NuGet vulnerability patches.
2. **Run `dotnet list package --vulnerable`** in CI/CD to fail builds when packages with known CVEs are present.
3. **Pin exact package versions** in `*.csproj` (already done) rather than using floating ranges to prevent unexpected upgrades.
4. **Audit transitive dependencies** periodically with `dotnet list package --include-transitive`.

```shell
# Add to CI/CD pipeline
dotnet list package --vulnerable --include-transitive
```

---

## Pre-production Checklist

### Must-do before first production deployment

- [ ] **JWT middleware implemented** — `Infrastructure/Authentication/` is currently a placeholder. No request reaches a protected resource via HTTP-level authorization.
- [ ] **`[Authorize]` applied to controllers** — Apply `[Authorize]` at class level; use `[AllowAnonymous]` only for explicitly public endpoints.
- [ ] **`ICurrentUser` implemented** — The current placeholder throws `NotImplementedException`; any authenticated operation will fail.
- [ ] **Production secrets configured** — All items in the [Secret Management](#secret-management) table must be set via environment variables or a secrets manager. No production password should appear in `appsettings.json`.
- [ ] **`Cors:AllowedOrigins` configured** — Set the exact production frontend origin(s). Do not deploy with an empty `AllowedOrigins` if a frontend needs to access the API from a browser.
- [ ] **`AllowedHosts` restricted** — Change `"AllowedHosts": "*"` in `appsettings.json` to the actual production hostname to prevent host header injection attacks.
- [ ] **Database credentials rotated** — The `postgres/postgres` development credentials in `appsettings.json` must never reach a production database.
- [ ] **HTTPS certificate configured** — Ensure a valid TLS certificate is configured for Kestrel or the reverse proxy in production.

### Should-do before scaling to production

- [ ] **Enable HSTS preload** — Once the domain and certificate are stable, submit to the HSTS preload list and set `Preload = true`.
- [ ] **Add antivirus scanning** to the file upload pipeline once implemented.
- [ ] **Enable `dotnet list package --vulnerable`** in CI/CD.
- [ ] **Review `Permissions-Policy`** header to ensure it reflects actual browser feature requirements.
- [ ] **WAF / API Gateway** — Consider placing a WAF (Azure API Management, AWS API Gateway, Nginx + ModSecurity) in front of the API to provide an additional layer of protection against common web attacks.

### Operational security

- [ ] **Structured logging** is implemented (Serilog). Ensure logs are shipped to a SIEM or log aggregator (Elastic, Splunk, Azure Monitor) in production.
- [ ] **OpenTelemetry traces and metrics** are implemented. Configure `Observability:OtlpEndpoint` to point to your observability backend (Grafana, Datadog, Azure Monitor).
- [ ] **Alerting** — Set up alerts on HTTP 5xx rate, authentication failure spikes, and rate-limiting violations.
- [ ] **Database connection pooling** — Review Npgsql connection pool settings for production load; the default pool size may be insufficient.
- [ ] **Redis TLS** — Set `Redis:Ssl: true` and configure a TLS-enabled Redis endpoint in production. Do not use an unencrypted Redis connection for a production inventory system.
