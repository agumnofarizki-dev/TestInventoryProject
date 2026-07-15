using InventoryManagement.API.Extensions;
using InventoryManagement.Application;
using InventoryManagement.Infrastructure;
using InventoryManagement.Infrastructure.Seeding;
using InventoryManagement.Persistence.Extensions;

var builder = WebApplication.CreateBuilder(args);

// Suppress the "Server: Kestrel" response header that would otherwise
// advertise the web server technology stack to potential attackers.
builder.WebHost.ConfigureKestrel(kestrel => kestrel.AddServerHeader = false);

// Serilog must be configured first so that all subsequent startup-time log
// events (host building, DI validation) are routed through Serilog rather
// than the default console provider. This also ensures that the Bootstrap
// logger captures any fatal exception that occurs before the host is built.
builder.AddSerilogLogging();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddPresentation(builder.Configuration, builder.Environment);

// Reduce bcrypt cost in Development so login is not CPU-bound during load testing.
if (builder.Environment.IsDevelopment())
    builder.Services.Configure<Microsoft.AspNetCore.Identity.PasswordHasherOptions>(
        o => o.IterationCount = 10_000);

var app = builder.Build();

// ── Development-only database seeding ────────────────────────────────────────
// Seeding runs once per startup in Development — never in Production.
// The check is explicit so that accidentally misconfigured environments
// (e.g. ASPNETCORE_ENVIRONMENT not set) default to safe behaviour.
if (app.Environment.IsDevelopment())
{
    await using var seedScope = app.Services.CreateAsyncScope();
    var seeder = seedScope.ServiceProvider.GetRequiredService<IDatabaseSeeder>();
    await seeder.SeedAsync();
}
// ─────────────────────────────────────────────────────────────────────────────

app.UsePresentation();

app.Run();

// Exposes the compiler-generated Program type to WebApplicationFactory<Program>
// in the integration test project.
public partial class Program { }

// Required for WebApplicationFactory<Program> in integration tests.
public partial class Program { }
