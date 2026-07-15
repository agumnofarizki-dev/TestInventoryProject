// ── Extensions ────────────────────────────────────────────────────────────────
//
// This folder will contain per-concern DI extension methods called from
// DependencyInjection.AddInfrastructure().  Splitting registration into small
// focused methods keeps DependencyInjection.cs thin and makes it easy to stub
// individual services in integration tests.
//
// Planned extension methods:
//
//   ServiceCollectionExtensions.cs
//     AddCurrentUser(this IServiceCollection)
//       services.AddHttpContextAccessor();
//       services.AddScoped<ICurrentUser, CurrentUserService>();
//
//     AddClock(this IServiceCollection)
//       services.AddSingleton<IDateTime, DateTimeService>();
//
//     AddCaching(this IServiceCollection, IConfiguration)
//       services.Configure<CacheSettings>(configuration.GetSection("CacheSettings"));
//       services.AddDistributedMemoryCache();      // dev/test
//       // or services.AddStackExchangeRedisCache(...);  // production
//       services.AddScoped<ICacheService, CacheService>();
//
//     AddEmail(this IServiceCollection, IConfiguration)
//       services.Configure<EmailSettings>(configuration.GetSection("EmailSettings"));
//       services.AddScoped<IEmailService, EmailService>();
//
//     AddFileStorage(this IServiceCollection, IConfiguration)
//       services.Configure<StorageSettings>(configuration.GetSection("StorageSettings"));
//       services.AddScoped<IImageStorage, ImageStorageService>();
//
//     AddIdentityInfrastructure(this IServiceCollection, IConfiguration)
//       services.AddScoped<IIdentityService, IdentityService>();
//       services.Configure<JwtSettings>(configuration.GetSection("JwtSettings"));
//       services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();

namespace InventoryManagement.Infrastructure.Extensions;
