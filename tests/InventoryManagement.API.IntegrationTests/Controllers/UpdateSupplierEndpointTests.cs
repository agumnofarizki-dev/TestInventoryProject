using System.Text.Json;
using InventoryManagement.Application.Features.Supplier.Update;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>PUT /api/v1/suppliers/{id}</c>.
/// </summary>
public sealed class UpdateSupplierEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/suppliers";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public UpdateSupplierEndpointTests()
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

    private async Task<Guid> SeedSupplierAsync(string name = "Original Name", string email = "original@supplier.com")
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

    private static UpdateSupplierRequest ValidUpdateRequest(string name = "Updated Name", string email = "updated@supplier.com") =>
        new(
            Name:              name,
            Email:             email,
            Phone:             null,
            AddressStreet:     null,
            AddressCity:       null,
            AddressState:      null,
            AddressPostalCode: null,
            AddressCountry:    null,
            ContactPerson:     null,
            Notes:             null);

    private static async Task AssertProblemDetailsAsync(HttpResponseMessage response, int expectedStatus)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.TryGetProperty("status", out var s).Should().BeTrue();
        s.GetInt32().Should().Be(expectedStatus);
    }

    // ── 200 OK ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Put_ValidRequest_Returns200Ok()
    {
        var id = await SeedSupplierAsync();

        var response = await _client.PutAsJsonAsync($"{BaseEndpoint}/{id}", ValidUpdateRequest());

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<UpdateSupplierResponse>(JsonOptions);
        body!.Id.Should().Be(id);
    }

    [Fact]
    public async Task Put_ValidRequest_DatabaseReflectsChanges()
    {
        var id = await SeedSupplierAsync("Old Name", "old@email.com");

        await _client.PutAsJsonAsync($"{BaseEndpoint}/{id}", ValidUpdateRequest("New Name", "new@email.com"));

        await _factory.SeedAsync(async db =>
        {
            var saved = await db.Suppliers.FirstOrDefaultAsync(s => s.Id == id);
            saved!.Name.Should().Be("New Name");
            saved.Email.Value.Should().Be("new@email.com");
        });
    }

    [Fact]
    public async Task Put_SameNameAsOwn_Returns200Ok()
    {
        var id = await SeedSupplierAsync("Same Name", "same@email.com");

        var response = await _client.PutAsJsonAsync(
            $"{BaseEndpoint}/{id}",
            ValidUpdateRequest("Same Name", "same@email.com"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Put_ClearContactPerson_Returns200Ok()
    {
        var id = await SeedSupplierAsync();

        var request = ValidUpdateRequest() with { ContactPerson = null };
        var response = await _client.PutAsJsonAsync($"{BaseEndpoint}/{id}", request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ── 404 Not Found ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Put_NonExistentSupplier_Returns404NotFound()
    {
        var response = await _client.PutAsJsonAsync(
            $"{BaseEndpoint}/{Guid.NewGuid()}",
            ValidUpdateRequest());

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await AssertProblemDetailsAsync(response, StatusCodes.Status404NotFound);
    }

    // ── 409 Conflict — duplicate name ─────────────────────────────────────────

    [Fact]
    public async Task Put_NameTakenByOtherSupplier_Returns409Conflict()
    {
        await SeedSupplierAsync("Taken Name", "taken@name.com");
        var id = await SeedSupplierAsync("My Supplier", "my@supplier.com");

        var response = await _client.PutAsJsonAsync(
            $"{BaseEndpoint}/{id}",
            ValidUpdateRequest("Taken Name", "my@supplier.com"));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AssertProblemDetailsAsync(response, StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task Put_DuplicateName_ProblemDetails_ContainsDuplicateNameCode()
    {
        await SeedSupplierAsync("Reserved Name", "reserved@name.com");
        var id = await SeedSupplierAsync("Another Supplier", "another@supplier.com");

        var response = await _client.PutAsJsonAsync(
            $"{BaseEndpoint}/{id}",
            ValidUpdateRequest("Reserved Name", "another@supplier.com"));

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString().Should().Be("Supplier.DuplicateName");
    }

    // ── 409 Conflict — duplicate email ────────────────────────────────────────

    [Fact]
    public async Task Put_EmailTakenByOtherSupplier_Returns409Conflict()
    {
        await SeedSupplierAsync("Alpha Corp", "shared@email.com");
        var id = await SeedSupplierAsync("Beta Corp", "beta@corp.com");

        var response = await _client.PutAsJsonAsync(
            $"{BaseEndpoint}/{id}",
            ValidUpdateRequest("Beta Corp", "shared@email.com"));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AssertProblemDetailsAsync(response, StatusCodes.Status409Conflict);
    }

    // ── 422 Unprocessable Entity — validation ─────────────────────────────────

    [Fact]
    public async Task Put_EmptyName_Returns422UnprocessableEntity()
    {
        var id = await SeedSupplierAsync();

        var response = await _client.PutAsJsonAsync(
            $"{BaseEndpoint}/{id}",
            ValidUpdateRequest("", "updated@supplier.com"));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Put_InvalidEmailFormat_Returns422UnprocessableEntity()
    {
        var id = await SeedSupplierAsync();

        var response = await _client.PutAsJsonAsync(
            $"{BaseEndpoint}/{id}",
            ValidUpdateRequest("Updated Name", "not-an-email"));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Put_EmptyStringPhone_Returns422UnprocessableEntity()
    {
        var id = await SeedSupplierAsync();

        var response = await _client.PutAsJsonAsync(
            $"{BaseEndpoint}/{id}",
            ValidUpdateRequest() with { Phone = "" });

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
