// ── Caching ───────────────────────────────────────────────────────────────────
//
// This folder will contain:
//
//   CacheService.cs
//     Implements Application.Interfaces.ICacheService.
//     Wraps IDistributedCache (already referenced via
//     Microsoft.Extensions.Caching.Abstractions) so that the backing store
//     (in-memory for development, Redis for production) is swapped via DI
//     registration, not code changes.
//
//     Serialisation: System.Text.Json with camelCase naming policy.
//     Key convention: "{Entity}:{Discriminator}", e.g. "Products:All".
//
//   CacheSettings.cs
//     Strongly-typed options class bound from appsettings.json:
//     { "CacheSettings": { "DefaultAbsoluteExpirationMinutes": 60 } }
//
// Dependencies added when Redis is chosen as the provider:
//   StackExchange.Redis + Microsoft.Extensions.Caching.StackExchangeRedis

namespace InventoryManagement.Infrastructure.Caching;
