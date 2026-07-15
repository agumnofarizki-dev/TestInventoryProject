using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using InventoryManagement.Application.Features.Category.GetById;
using InventoryManagement.Domain.Entities;
using Microsoft.AspNetCore.Http;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>Real-pipeline integration tests for <c>GET /api/v1/categories/{id}</c>.</summary>
public sealed class GetCategoryByIdEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/categories";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetCategoryByIdEndpointTests()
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

    private async Task<Guid> SeedCategoryAsync(string name = "Test Category", string? description = null)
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

    // ── 200 OK ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_ExistingCategory_Returns200Ok()
    {
        var id = await SeedCategoryAsync("Electrical", "Electrical supplies");

        var response = await _client.GetAsync(EndpointFor(id));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Get_ExistingCategory_ResponseBodyHasCorrectFields()
    {
        var id = await SeedCategoryAsync("Plumbing", "Plumbing supplies");

        var response = await _client.GetAsync(EndpointFor(id));
        var body     = await response.Content.ReadFromJsonAsync<GetCategoryByIdResponse>(JsonOptions);

        body.Should().NotBeNull();
        body!.Id.Should().Be(id);
        body.Name.Should().Be("Plumbing");
        body.Description.Should().Be("Plumbing supplies");
        body.CreatedBy.Should().Be(TestCurrentUser.FixedUserId);
        body.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Get_CategoryWithNullDescription_Returns200OkWithNullDescription()
    {
        var id = await SeedCategoryAsync("Painting", description: null);

        var response = await _client.GetAsync(EndpointFor(id));
        var body     = await response.Content.ReadFromJsonAsync<GetCategoryByIdResponse>(JsonOptions);

        body!.Description.Should().BeNull();
    }

    // ── 404 Not Found ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_NonExistentId_Returns404NotFound()
    {
        var response = await _client.GetAsync(EndpointFor(Guid.NewGuid()));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Get_NonExistentId_ProblemDetails_ContainsCategoryNotFoundCode()
    {
        var response = await _client.GetAsync(EndpointFor(Guid.NewGuid()));

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString().Should().Be("Category.NotFound");
        doc.RootElement.GetProperty("status").GetInt32().Should().Be(StatusCodes.Status404NotFound);
    }
}
