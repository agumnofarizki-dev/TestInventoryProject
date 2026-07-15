using System.Text.Json;
using InventoryManagement.Application.Features.Supplier.GetById;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.AspNetCore.Http;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/suppliers/{id}</c>.
/// </summary>
public sealed class GetSupplierByIdEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/suppliers";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetSupplierByIdEndpointTests()
    {
        _factory = new RealPipelineWebApplicationFactory();
        _client  = _factory.CreateClient();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private static readonly JsonSerializerOptions JsonOptions =
        new() { PropertyNameCaseInsensitive = true };

    private async Task<Guid> SeedSupplierAsync(string name = "Acme Corp", string email = "acme@example.com")
    {
        Guid id = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var supplier = new Supplier(
                name:          name,
                email:         Email.Of(email),
                phone:         null,
                address:       null,
                contactPerson: null,
                notes:         null,
                createdBy:     TestCurrentUser.FixedUserId,
                timestamp:     DateTime.UtcNow);
            db.Suppliers.Add(supplier);
            id = supplier.Id;
            return Task.CompletedTask;
        });
        return id;
    }

    // ── 200 OK ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_ExistingSupplier_Returns200Ok()
    {
        var id = await SeedSupplierAsync();

        var response = await _client.GetAsync($"{BaseEndpoint}/{id}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Get_ExistingSupplier_ReturnsCorrectResponseBody()
    {
        var id = await SeedSupplierAsync("Beta Supplies", "beta@supplies.com");

        var response = await _client.GetAsync($"{BaseEndpoint}/{id}");
        var body     = await response.Content.ReadFromJsonAsync<GetSupplierByIdResponse>(JsonOptions);

        body.Should().NotBeNull();
        body!.Id.Should().Be(id);
        body.Name.Should().Be("Beta Supplies");
        body.Email.Should().Be("beta@supplies.com");
    }

    [Fact]
    public async Task Get_SupplierWithNullOptionalFields_ReturnsNullsInResponse()
    {
        var id = await SeedSupplierAsync("Gamma Co", "gamma@co.com");

        var response = await _client.GetAsync($"{BaseEndpoint}/{id}");
        var body     = await response.Content.ReadFromJsonAsync<GetSupplierByIdResponse>(JsonOptions);

        body!.Phone.Should().BeNull();
        body.ContactPerson.Should().BeNull();
        body.Notes.Should().BeNull();
        body.AddressStreet.Should().BeNull();
    }

    // ── 404 Not Found ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_NonExistentSupplier_Returns404NotFound()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Get_NonExistentSupplier_ProblemDetails_ContainsSupplierNotFoundCode()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}/{Guid.NewGuid()}");

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString().Should().Be("Supplier.NotFound");
    }
}
