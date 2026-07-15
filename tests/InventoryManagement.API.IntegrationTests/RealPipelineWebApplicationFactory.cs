using InventoryManagement.Application.Interfaces;
using InventoryManagement.Persistence.Contexts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace InventoryManagement.API.IntegrationTests;

/// <summary>
/// WebApplicationFactory for real-pipeline integration tests.
///
/// Unlike <see cref="ApiWebApplicationFactory"/>, this factory does NOT mock
/// MediatR or any controllers.  The entire request pipeline runs as in
/// production; only the database and the current-user identity are swapped:
///
/// <list type="bullet">
///   <item>
///     The Npgsql/PostgreSQL <see cref="ApplicationDbContext"/> is replaced with
///     an EF Core InMemory database so tests have no external dependencies.
///   </item>
///   <item>
///     <see cref="ICurrentUser"/> is replaced with <see cref="TestCurrentUser"/>
///     so that <see cref="AuthorizationBehavior"/> (which requires
///     <c>IsAuthenticated == true</c>) and <c>CreateProductTypeConverter</c>
///     (which dereferences <c>UserId!.Value</c>) both succeed.
///   </item>
/// </list>
///
/// Each factory instance owns a uniquely named in-memory database, giving full
/// isolation between different test classes.  Tests within the same class share
/// the database, so each test must seed only the data it needs and use unique
/// identifiers (e.g. distinct SKUs) to avoid cross-test interference.
/// </summary>
public sealed class RealPipelineWebApplicationFactory
    : WebApplicationFactory<Program>
{
    // A fresh GUID-named database per factory instance keeps test classes isolated.
    private readonly string _dbName = $"IntegrationTestDb_{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            // ── Replace Npgsql DbContext with EF Core InMemory ────────────────
            // The Persistence layer registers DbContextOptions<ApplicationDbContext>
            // backed by Npgsql.  Remove that descriptor and substitute an InMemory
            // one so tests run without a PostgreSQL instance.
            var npgsqlDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>));
            if (npgsqlDescriptor is not null)
                services.Remove(npgsqlDescriptor);

            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseInMemoryDatabase(_dbName));

            // ── Replace ICurrentUser placeholder with a test stub ─────────────
            // The Infrastructure layer registers a placeholder that throws
            // NotImplementedException.  Remove all existing registrations and add
            // a deterministic authenticated stub so AuthorizationBehavior passes
            // and audit fields in CreateProductTypeConverter are populated.
            services.RemoveAll<ICurrentUser>();
            services.AddScoped<ICurrentUser>(_ => new TestCurrentUser());

            // ── Replace ICacheService with a no-op implementation ─────────────
            // The production ICacheService is backed by Redis.  Using a real Redis
            // instance in integration tests causes cross-test cache pollution:
            // tests that share a cache key (e.g. "Dashboard:Summary") would see
            // data seeded by a different test instead of their own seed state.
            // NullCacheService always returns a cache miss so each test exercises
            // the full handler path with its own in-memory database state.
            services.RemoveAll<ICacheService>();
            services.AddScoped<ICacheService, NullCacheService>();

            // Override the JWT Bearer default with a no-op handler so the
            // FallbackPolicy (RequireAuthenticatedUser) is satisfied in tests.
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                options.DefaultChallengeScheme    = TestAuthHandler.SchemeName;
                options.DefaultScheme             = TestAuthHandler.SchemeName;
            })
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                TestAuthHandler.SchemeName, _ => { });
        });
    }

    /// <summary>
    /// Seeds data into the shared in-memory database outside the HTTP request
    /// pipeline.  A dedicated scope is created so the seed does not bleed into
    /// any subsequent request's DbContext scope.
    /// </summary>
    /// <param name="seed">
    /// Action that adds entities to the provided <see cref="ApplicationDbContext"/>.
    /// <see cref="Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync(CancellationToken)"/>
    /// is called automatically after the action completes.
    /// </param>
    public async Task SeedAsync(Func<ApplicationDbContext, Task> seed)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await seed(db);
        await db.SaveChangesAsync();
    }
}

/// <summary>
/// Deterministic authenticated identity for real-pipeline integration tests.
///
/// <list type="bullet">
///   <item><see cref="IsAuthenticated"/> = <c>true</c> satisfies <c>AuthorizationBehavior</c>.</item>
///   <item><see cref="UserId"/> returns a fixed, non-null <see cref="Guid"/> satisfying
///         <c>CreateProductTypeConverter</c> which calls <c>UserId!.Value</c>.</item>
/// </list>
/// </summary>
internal sealed class TestCurrentUser : ICurrentUser
{
    /// <summary>Fixed user id used for audit fields in seeded and created entities.</summary>
    public static readonly Guid FixedUserId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    public Guid?                 UserId          => FixedUserId;
    public string?               UserName        => "integration-test-user";
    public string?               Email           => "test@example.com";
    public IReadOnlyList<string> Roles           => Array.Empty<string>();
    public bool                  IsAuthenticated => true;

    public bool IsInRole(string role) => false;
}
