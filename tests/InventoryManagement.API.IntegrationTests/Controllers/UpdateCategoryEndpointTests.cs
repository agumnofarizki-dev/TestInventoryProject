using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using InventoryManagement.Application.Features.Category.Update;
using InventoryManagement.Domain.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>Real-pipeline integration tests for <c>PUT /api/v1/categories/{id}</c>.</summary>
public sealed class UpdateCategoryEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/categories";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public UpdateCategoryEndpointTests()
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

    private static string EndpointFor(Guid id) => $"{BaseEndpoint}/{id}";

    private static async Task AssertProblemDetailsAsync(HttpResponseMessage response, int expectedStatus)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.TryGetProperty("type",   out _).Should().BeTrue();
        doc.RootElement.TryGetProperty("status", out var s).Should().BeTrue();
        s.GetInt32().Should().Be(expectedStatus);
    }

    private async Task<Guid> SeedCategoryAsync(string name, string? description = null)
    {
        Guid id = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var cat = new Category(name, description, TestCurrentUser.FixedUserId, DateTime.UtcNow);
            db.Categories.Add(cat);
            id = cat.Id;
            return Task.CompletedTask;
        });
        return id;
    }

    private static UpdateCategoryRequest ValidRequest(string name = "Updated Name") =>
        new(Name: name, Description: "Updated description");

    // ── 200 OK — happy path ───────────────────────────────────────────────────

    [Fact]
    public async Task Put_ValidRequest_Returns200Ok()
    {
        var id = await SeedCategoryAsync("Original Name");

        var response = await _client.PutAsJsonAsync(EndpointFor(id), ValidRequest());

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<UpdateCategoryResponse>(JsonOptions);
        body!.Id.Should().Be(id);
        body.Message.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Put_ValidRequest_DatabaseReflectsChanges()
    {
        var id = await SeedCategoryAsync("Old Name", "Old desc");

        var response = await _client.PutAsJsonAsync(
            EndpointFor(id),
            new UpdateCategoryRequest("New Name", "New desc"));
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        await _factory.SeedAsync(async db =>
        {
            var saved = await db.Categories.FindAsync(id);
            saved!.Name.Should().Be("New Name");
            saved.Description.Should().Be("New desc");
            saved.UpdatedBy.Should().Be(TestCurrentUser.FixedUserId);
        });
    }

    [Fact]
    public async Task Put_SameNameAsOwn_Returns200Ok()
    {
        var id = await SeedCategoryAsync("My Category");

        var response = await _client.PutAsJsonAsync(EndpointFor(id), ValidRequest("My Category"));

        response.StatusCode.Should().Be(HttpStatusCode.OK, "re-submitting the same name must not be a conflict");
    }

    [Fact]
    public async Task Put_ClearDescription_Returns200Ok()
    {
        var id = await SeedCategoryAsync("With Desc", "Initial description");

        var response = await _client.PutAsJsonAsync(EndpointFor(id), new UpdateCategoryRequest("With Desc", null));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ── 404 Not Found ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Put_NonExistentCategory_Returns404NotFound()
    {
        var response = await _client.PutAsJsonAsync(EndpointFor(Guid.NewGuid()), ValidRequest());

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await AssertProblemDetailsAsync(response, StatusCodes.Status404NotFound);
    }

    // ── 409 Conflict — duplicate name ─────────────────────────────────────────

    [Fact]
    public async Task Put_NameTakenByAnotherCategory_Returns409Conflict()
    {
        await SeedCategoryAsync("Taken Name");
        var id = await SeedCategoryAsync("My Category");

        var response = await _client.PutAsJsonAsync(EndpointFor(id), ValidRequest("Taken Name"));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AssertProblemDetailsAsync(response, StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task Put_DuplicateName_ProblemDetails_ContainsDuplicateNameCode()
    {
        await SeedCategoryAsync("Conflict Name");
        var id = await SeedCategoryAsync("My Own Name");

        var response = await _client.PutAsJsonAsync(EndpointFor(id), ValidRequest("Conflict Name"));

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString().Should().Be("Category.DuplicateName");
    }

    // ── 422 Unprocessable Entity — validation ─────────────────────────────────

    [Fact]
    public async Task Put_EmptyName_Returns422UnprocessableEntity()
    {
        var id = await SeedCategoryAsync("Valid Cat");

        var response = await _client.PutAsJsonAsync(EndpointFor(id), new UpdateCategoryRequest("", null));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Put_EmptyStringDescription_Returns422UnprocessableEntity()
    {
        var id = await SeedCategoryAsync("Valid Cat 2");

        var response = await _client.PutAsJsonAsync(EndpointFor(id), new UpdateCategoryRequest("Valid Cat 2", ""));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
