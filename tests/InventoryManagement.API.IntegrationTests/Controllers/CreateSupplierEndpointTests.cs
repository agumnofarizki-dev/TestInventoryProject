using System.Text.Json;
using InventoryManagement.Application.Features.Supplier.Create;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.AspNetCore.Http;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>POST /api/v1/suppliers</c>.
/// Each test class instance owns a fresh in-memory database via <see cref="IAsyncLifetime"/>.
/// </summary>
public sealed class CreateSupplierEndpointTests : IAsyncLifetime
{
    private const string Endpoint = "/api/v1/suppliers";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public CreateSupplierEndpointTests()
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

    private static async Task AssertProblemDetailsAsync(HttpResponseMessage response, int expectedStatus)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.TryGetProperty("type",   out _).Should().BeTrue();
        doc.RootElement.TryGetProperty("title",  out _).Should().BeTrue();
        doc.RootElement.TryGetProperty("status", out var s).Should().BeTrue();
        s.GetInt32().Should().Be(expectedStatus);
    }

    private static CreateSupplierRequest ValidRequest(string name = "Acme Corp") =>
        new(
            Name:              name,
            Email:             "contact@acme.com",
            Phone:             null,
            AddressStreet:     null,
            AddressCity:       null,
            AddressState:      null,
            AddressPostalCode: null,
            AddressCountry:    null,
            ContactPerson:     null,
            Notes:             null);

    // ── 201 Created ───────────────────────────────────────────────────────────

    [Fact]
    public async Task Post_ValidRequest_Returns201Created()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest());

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();

        var body = await response.Content.ReadFromJsonAsync<CreateSupplierResponse>(JsonOptions);
        body!.Id.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task Post_ValidRequest_LocationHeaderPointsToNewResource()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest("Beta Supplies"));
        var body     = await response.Content.ReadFromJsonAsync<CreateSupplierResponse>(JsonOptions);

        response.Headers.Location!.ToString()
            .Should().Contain(body!.Id.ToString());
    }

    [Fact]
    public async Task Post_AllOptionalFieldsNull_Returns201Created()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest("Gamma Goods"));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Post_WithPhone_Returns201Created()
    {
        var request = ValidRequest("Delta Dist") with { Phone = "+628123456789" };
        var response = await _client.PostAsJsonAsync(Endpoint, request);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // ── 409 Conflict — duplicate name ─────────────────────────────────────────

    [Fact]
    public async Task Post_DuplicateName_Returns409Conflict()
    {
        await _client.PostAsJsonAsync(Endpoint, ValidRequest("Omega Inc"));
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest("Omega Inc") with { Email = "other@omega.com" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AssertProblemDetailsAsync(response, StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task Post_DuplicateName_CaseInsensitive_Returns409Conflict()
    {
        await _client.PostAsJsonAsync(Endpoint, ValidRequest("Sigma Supply"));
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest("sigma supply") with { Email = "other@sigma.com" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Post_DuplicateName_ProblemDetails_ContainsDuplicateNameCode()
    {
        await _client.PostAsJsonAsync(Endpoint, ValidRequest("Tau Trading"));
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest("Tau Trading") with { Email = "other@tau.com" });

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString().Should().Be("Supplier.DuplicateName");
    }

    // ── 409 Conflict — duplicate email ────────────────────────────────────────

    [Fact]
    public async Task Post_DuplicateEmail_Returns409Conflict()
    {
        await _client.PostAsJsonAsync(Endpoint, ValidRequest("Upsilon Corp"));
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest("Different Name") with { Email = "contact@acme.com" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AssertProblemDetailsAsync(response, StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task Post_DuplicateEmail_ProblemDetails_ContainsDuplicateEmailCode()
    {
        await _client.PostAsJsonAsync(Endpoint, ValidRequest("Phi Parts"));
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest("Another Name") with { Email = "contact@acme.com" });

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString().Should().Be("Supplier.DuplicateEmail");
    }

    // ── 422 Unprocessable Entity — validation ─────────────────────────────────

    [Fact]
    public async Task Post_EmptyName_Returns422UnprocessableEntity()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest("") with { Name = "" });

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task Post_NameExceedsMaxLength_Returns422UnprocessableEntity()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest(new string('A', 201)));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Post_EmptyEmail_Returns422UnprocessableEntity()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest("Rho Corp") with { Email = "" });

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Post_InvalidEmailFormat_Returns422UnprocessableEntity()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest("Nu Wholesale") with { Email = "not-an-email" });

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Post_EmptyStringPhone_Returns422UnprocessableEntity()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest("Xi Dist") with { Phone = "" });

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
