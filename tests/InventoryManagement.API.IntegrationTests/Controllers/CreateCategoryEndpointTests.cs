using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using InventoryManagement.Application.Features.Category.Create;
using Microsoft.AspNetCore.Http;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>POST /api/v1/categories</c>.
/// Each test is isolated via <see cref="IAsyncLifetime"/> and a fresh InMemory database.
/// </summary>
public sealed class CreateCategoryEndpointTests : IAsyncLifetime
{
    private const string Endpoint = "/api/v1/categories";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public CreateCategoryEndpointTests()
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

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private static async Task AssertProblemDetailsAsync(HttpResponseMessage response, int expectedStatus)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.TryGetProperty("type",   out _).Should().BeTrue();
        doc.RootElement.TryGetProperty("title",  out _).Should().BeTrue();
        doc.RootElement.TryGetProperty("status", out var s).Should().BeTrue();
        s.GetInt32().Should().Be(expectedStatus);
    }

    private static CreateCategoryRequest ValidRequest(string name = "Electronics") =>
        new(Name: name, Description: "Consumer electronics category");

    // ── 201 Created ───────────────────────────────────────────────────────────

    [Fact]
    public async Task Post_ValidRequest_Returns201Created()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest());

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();

        var body = await response.Content.ReadFromJsonAsync<CreateCategoryResponse>(JsonOptions);
        body!.Id.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task Post_ValidRequest_LocationHeaderPointsToNewResource()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest("Clothing"));
        var body     = await response.Content.ReadFromJsonAsync<CreateCategoryResponse>(JsonOptions);

        response.Headers.Location!.ToString()
            .Should().Contain(body!.Id.ToString());
    }

    [Fact]
    public async Task Post_NullDescription_Returns201Created()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, new CreateCategoryRequest("Tools", null));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // ── 409 Conflict — duplicate name ─────────────────────────────────────────

    [Fact]
    public async Task Post_DuplicateName_Returns409Conflict()
    {
        await _client.PostAsJsonAsync(Endpoint, ValidRequest("Furniture"));
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest("Furniture"));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AssertProblemDetailsAsync(response, StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task Post_DuplicateName_CaseInsensitive_Returns409Conflict()
    {
        await _client.PostAsJsonAsync(Endpoint, ValidRequest("Sports"));
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest("sports"));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Post_DuplicateName_ProblemDetails_ContainsDuplicateNameCode()
    {
        await _client.PostAsJsonAsync(Endpoint, ValidRequest("Groceries"));
        var response = await _client.PostAsJsonAsync(Endpoint, ValidRequest("Groceries"));

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString().Should().Be("Category.DuplicateName");
    }

    // ── 422 Unprocessable Entity — validation ─────────────────────────────────

    [Fact]
    public async Task Post_EmptyName_Returns422UnprocessableEntity()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, new CreateCategoryRequest("", null));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task Post_NameExceedsMaxLength_Returns422UnprocessableEntity()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, new CreateCategoryRequest(new string('A', 101), null));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Post_EmptyStringDescription_Returns422UnprocessableEntity()
    {
        var response = await _client.PostAsJsonAsync(Endpoint, new CreateCategoryRequest("Books", ""));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
