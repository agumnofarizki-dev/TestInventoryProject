using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>Real-pipeline integration tests for <c>DELETE /api/v1/categories/{id}</c>.</summary>
public sealed class DeleteCategoryEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/categories";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public DeleteCategoryEndpointTests()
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

    private static string EndpointFor(Guid id) => $"{BaseEndpoint}/{id}";

    private static async Task AssertProblemDetailsAsync(HttpResponseMessage response, int expectedStatus)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.TryGetProperty("type",   out _).Should().BeTrue();
        doc.RootElement.TryGetProperty("status", out var s).Should().BeTrue();
        s.GetInt32().Should().Be(expectedStatus);
    }

    private async Task<Guid> SeedCategoryAsync(string name = "Delete Test Category")
    {
        Guid id = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var cat = new Category(name, null, TestCurrentUser.FixedUserId, DateTime.UtcNow);
            db.Categories.Add(cat);
            id = cat.Id;
            return Task.CompletedTask;
        });
        return id;
    }

    private async Task<Guid> SeedSoftDeletedCategoryAsync(string name)
    {
        var id       = await SeedCategoryAsync(name);
        var response = await _client.DeleteAsync(EndpointFor(id));
        response.StatusCode.Should().Be(HttpStatusCode.NoContent, "first delete must succeed");
        return id;
    }

    private async Task<Guid> SeedCategoryWithProductAsync(string categoryName, string sku)
    {
        Guid catId = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var cat = new Category(categoryName, null, TestCurrentUser.FixedUserId, DateTime.UtcNow);
            db.Categories.Add(cat);
            catId = cat.Id;

            var product = new Product(
                name:              "Product in Category",
                description:       null,
                sku:               Sku.Of(sku),
                barcode:           null,
                price:             Money.Of(100m),
                costPrice:         Money.Of(50m),
                initialStock:      0,
                lowStockThreshold: 5,
                categoryId:        catId,
                supplierId:        null,
                createdBy:         TestCurrentUser.FixedUserId,
                timestamp:         DateTime.UtcNow);
            db.Products.Add(product);
            return Task.CompletedTask;
        });
        return catId;
    }

    // ── 204 No Content — happy path ───────────────────────────────────────────

    [Fact]
    public async Task Delete_ExistingCategory_Returns204NoContent()
    {
        var id = await SeedCategoryAsync("To Delete");

        var response = await _client.DeleteAsync(EndpointFor(id));

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Delete_ExistingCategory_SetsIsDeletedFlagInDatabase()
    {
        var id = await SeedCategoryAsync("SoftDelete Flag Test");

        var response = await _client.DeleteAsync(EndpointFor(id));
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        await _factory.SeedAsync(async db =>
        {
            var saved = await db.Categories
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(c => c.Id == id);

            saved.Should().NotBeNull();
            saved!.IsDeleted.Should().BeTrue();
            saved.DeletedAt.Should().NotBeNull();
            saved.DeletedBy.Should().Be(TestCurrentUser.FixedUserId);
        });
    }

    [Fact]
    public async Task Delete_ExistingCategory_IsHiddenByQueryFilterAfterDeletion()
    {
        var id = await SeedCategoryAsync("Filter Test Category");

        await _client.DeleteAsync(EndpointFor(id));

        await _factory.SeedAsync(async db =>
        {
            var visible = await db.Categories.FirstOrDefaultAsync(c => c.Id == id);
            visible.Should().BeNull("soft-deleted category must be hidden by the global query filter");

            var raw = await db.Categories.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == id);
            raw.Should().NotBeNull("the row must still exist in the database");
            raw!.IsDeleted.Should().BeTrue();
        });
    }

    [Fact]
    public async Task Delete_ExistingCategory_GetEndpointReturns404AfterDeletion()
    {
        var id = await SeedCategoryAsync("Get After Delete");

        await _client.DeleteAsync(EndpointFor(id));

        var getResponse = await _client.GetAsync($"{BaseEndpoint}/{id}");
        getResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ── 404 Not Found ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Delete_NonExistentCategory_Returns404NotFound()
    {
        var response = await _client.DeleteAsync(EndpointFor(Guid.NewGuid()));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await AssertProblemDetailsAsync(response, StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task Delete_NonExistentCategory_ProblemDetails_ContainsCategoryNotFoundCode()
    {
        var response = await _client.DeleteAsync(EndpointFor(Guid.NewGuid()));

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString().Should().Be("Category.NotFound");
    }

    // ── 409 Conflict — already deleted ────────────────────────────────────────

    [Fact]
    public async Task Delete_AlreadyDeletedCategory_Returns409Conflict()
    {
        var id = await SeedSoftDeletedCategoryAsync("Already Deleted");

        var response = await _client.DeleteAsync(EndpointFor(id));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AssertProblemDetailsAsync(response, StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task Delete_AlreadyDeletedCategory_ProblemDetails_ContainsAlreadyDeletedCode()
    {
        var id = await SeedSoftDeletedCategoryAsync("Already Deleted Code");

        var response = await _client.DeleteAsync(EndpointFor(id));

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString().Should().Be("Category.AlreadyDeleted");
    }

    // ── 409 Conflict — has active products ────────────────────────────────────

    [Fact]
    public async Task Delete_CategoryWithActiveProducts_Returns409Conflict()
    {
        var catId = await SeedCategoryWithProductAsync("Category With Products", "DEL-CAT-PRD-001");

        var response = await _client.DeleteAsync(EndpointFor(catId));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AssertProblemDetailsAsync(response, StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task Delete_CategoryWithActiveProducts_ProblemDetails_ContainsHasActiveProductsCode()
    {
        var catId = await SeedCategoryWithProductAsync("Category With Products Code", "DEL-CAT-PRD-002");

        var response = await _client.DeleteAsync(EndpointFor(catId));

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString().Should().Be("Category.HasActiveProducts");
    }

    [Fact]
    public async Task Delete_CategoryWithActiveProducts_DoesNotModifyDatabase()
    {
        var catId = await SeedCategoryWithProductAsync("Protected Category", "DEL-CAT-PRD-003");

        var response = await _client.DeleteAsync(EndpointFor(catId));
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        await _factory.SeedAsync(async db =>
        {
            var cat = await db.Categories.FindAsync(catId);
            cat.Should().NotBeNull("category must not be deleted when it has active products");
            cat!.IsDeleted.Should().BeFalse();
        });
    }
}
