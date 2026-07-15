using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>DELETE /api/v1/products/{id}</c>.
///
/// <para>
/// Each test gets its own <see cref="RealPipelineWebApplicationFactory"/> instance
/// (and therefore its own isolated EF Core InMemory database) via
/// <see cref="IAsyncLifetime"/>.  xUnit creates a new class instance per test
/// method, so the constructor + <see cref="DisposeAsync"/> guarantee per-test
/// isolation with zero shared mutable state.
/// </para>
///
/// <para>
/// <strong>Naming convention:</strong> <c>Delete_&lt;Scenario&gt;_Returns&lt;ExpectedStatus&gt;</c>
/// </para>
///
/// <para>
/// <strong>Pipeline under test (real, no mocks):</strong>
/// HTTP → routing → <c>[ApiController]</c> → MediatR →
/// <c>AuthorizationBehavior</c> → <c>DeleteProductHandler</c> → EF Core InMemory.
/// </para>
/// </summary>
public sealed class DeleteProductEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/products";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public DeleteProductEndpointTests()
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

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string EndpointFor(Guid id) => $"{BaseEndpoint}/{id}";

    private static async Task AssertProblemDetailsAsync(
        HttpResponseMessage response, int expectedStatus)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);

        doc.RootElement.TryGetProperty("type",   out _)
           .Should().BeTrue("RFC 7807 ProblemDetails must contain a 'type' field");
        doc.RootElement.TryGetProperty("title",  out _)
           .Should().BeTrue("RFC 7807 ProblemDetails must contain a 'title' field");
        doc.RootElement.TryGetProperty("status", out var statusProp)
           .Should().BeTrue("RFC 7807 ProblemDetails must contain a 'status' field");

        statusProp.GetInt32().Should().Be(expectedStatus);
    }

    private async Task<Guid> SeedCategoryAsync()
    {
        Guid id = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var cat = new Category(
                name:        "Delete Test Category",
                description: null,
                createdBy:   TestCurrentUser.FixedUserId,
                timestamp:   DateTime.UtcNow);
            db.Categories.Add(cat);
            id = cat.Id;
            return Task.CompletedTask;
        });
        return id;
    }

    /// <summary>
    /// Seeds an active product and returns its id.
    /// </summary>
    private async Task<Guid> SeedProductAsync(Guid categoryId, string sku)
    {
        Guid productId = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var product = new Product(
                name:              "Product To Delete",
                description:       null,
                sku:               Sku.Of(sku),
                barcode:           null,
                price:             Money.Of(99m),
                costPrice:         Money.Of(50m),
                initialStock:      10,
                lowStockThreshold: 5,
                categoryId:        categoryId,
                supplierId:        null,
                createdBy:         TestCurrentUser.FixedUserId,
                timestamp:         DateTime.UtcNow);
            db.Products.Add(product);
            productId = product.Id;
            return Task.CompletedTask;
        });
        return productId;
    }

    /// <summary>
    /// Seeds a product and then calls the DELETE endpoint once so the product
    /// is already soft-deleted before the test's own assertion runs.
    /// </summary>
    private async Task<Guid> SeedSoftDeletedProductAsync(Guid categoryId, string sku)
    {
        var productId = await SeedProductAsync(categoryId, sku);
        var response  = await _client.DeleteAsync(EndpointFor(productId));
        response.StatusCode.Should().Be(HttpStatusCode.NoContent,
            "the first delete must succeed before the re-delete test can run");
        return productId;
    }

    // ── 204 No Content — happy path ───────────────────────────────────────────

    [Fact]
    public async Task Delete_ExistingProduct_Returns204NoContent()
    {
        // Arrange
        var categoryId = await SeedCategoryAsync();
        var productId  = await SeedProductAsync(categoryId, "DEL-HAPPY-001");

        // Act
        var response = await _client.DeleteAsync(EndpointFor(productId));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        // 204 No Content carries no body; HttpClient reports ContentLength as
        // null or 0 depending on the transport — both are acceptable.
        (response.Content.Headers.ContentLength ?? 0).Should().Be(0,
            "204 No Content must not carry a response body");
    }

    [Fact]
    public async Task Delete_ExistingProduct_SetsIsDeletedFlagInDatabase()
    {
        // Arrange
        var categoryId = await SeedCategoryAsync();
        var productId  = await SeedProductAsync(categoryId, "DEL-DBFLAG-001");

        // Act
        var response = await _client.DeleteAsync(EndpointFor(productId));
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Assert — read the row back bypassing the query filter to confirm the
        // soft-delete columns were written by the handler.
        await _factory.SeedAsync(async db =>
        {
            var saved = await db.Products
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(p => p.Id == productId);

            saved.Should().NotBeNull("the row must still exist after soft delete");
            saved!.IsDeleted.Should().BeTrue("IsDeleted must be set to true");
            saved.DeletedAt.Should().NotBeNull("DeletedAt must be populated");
            saved.DeletedBy.Should().Be(TestCurrentUser.FixedUserId,
                "DeletedBy must be the authenticated user's id");
        });
    }

    [Fact]
    public async Task Delete_ExistingProduct_SetsUpdatedAuditFields()
    {
        // Arrange
        var categoryId = await SeedCategoryAsync();
        var productId  = await SeedProductAsync(categoryId, "DEL-AUDIT-001");

        var beforeDelete = DateTime.UtcNow;

        // Act
        var response = await _client.DeleteAsync(EndpointFor(productId));
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var afterDelete = DateTime.UtcNow;

        // Assert — SoftDeleteEntity.Delete() calls SetUpdatedAudit() so the
        // UpdatedAt / UpdatedBy audit columns are also refreshed.
        await _factory.SeedAsync(async db =>
        {
            var saved = await db.Products
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(p => p.Id == productId);

            saved!.UpdatedBy.Should().Be(TestCurrentUser.FixedUserId);
            saved.UpdatedAt.Should().BeOnOrAfter(beforeDelete)
                .And.BeOnOrBefore(afterDelete);
        });
    }

    // ── Global query filter hides soft-deleted products ───────────────────────

    [Fact]
    public async Task Delete_ExistingProduct_IsHiddenByQueryFilterAfterDeletion()
    {
        // Arrange
        var categoryId = await SeedCategoryAsync();
        var productId  = await SeedProductAsync(categoryId, "DEL-FILTER-001");

        // Act
        var response = await _client.DeleteAsync(EndpointFor(productId));
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Assert — a standard query (no IgnoreQueryFilters) must not return
        // the deleted product.  This verifies that once the global query filter
        // HasQueryFilter(p => !p.IsDeleted) is wired, soft-deleted rows are
        // automatically hidden from all normal queries.
        //
        // Current state: the filter is architecturally planned and the handler
        // sets IsDeleted = true.  The test documents the expected contract so it
        // will catch any future regression where the filter is removed.
        await _factory.SeedAsync(async db =>
        {
            // Standard query — respects the global filter when wired
            var visibleViaStandardQuery = await db.Products
                .FirstOrDefaultAsync(p => p.Id == productId);

            visibleViaStandardQuery.Should().BeNull(
                "a soft-deleted product must not be visible through a standard (filtered) query");

            // IgnoreQueryFilters — always bypasses the filter; row must still exist
            var visibleViaUnfilteredQuery = await db.Products
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(p => p.Id == productId);

            visibleViaUnfilteredQuery.Should().NotBeNull(
                "the physical row must remain in the database after soft delete");
            visibleViaUnfilteredQuery!.IsDeleted.Should().BeTrue();
        });
    }

    [Fact]
    public async Task Delete_ExistingProduct_GetEndpointReturns404AfterDeletion()
    {
        // Arrange — create and soft-delete a product, then confirm the GET
        // endpoint also reports 404, proving that the query filter (or handler
        // guard) hides the deleted product from reads as well as from direct DB
        // queries.
        var categoryId = await SeedCategoryAsync();
        var productId  = await SeedProductAsync(categoryId, "DEL-GETAFTER-001");

        var deleteResponse = await _client.DeleteAsync(EndpointFor(productId));
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Act — attempt to retrieve the now-deleted product
        var getResponse = await _client.GetAsync(EndpointFor(productId));

        // Assert
        getResponse.StatusCode.Should().Be(HttpStatusCode.NotFound,
            "GET must return 404 for a soft-deleted product");
    }

    // ── 404 Not Found — product never existed ─────────────────────────────────

    [Fact]
    public async Task Delete_NonExistentProduct_Returns404NotFound()
    {
        // Arrange — a GUID that was never seeded
        var nonExistentId = Guid.NewGuid();

        // Act
        var response = await _client.DeleteAsync(EndpointFor(nonExistentId));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await AssertProblemDetailsAsync(response, StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task Delete_NonExistentProduct_ProblemDetails_ContainsProductNotFoundCode()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();

        // Act
        var response = await _client.DeleteAsync(EndpointFor(nonExistentId));

        // Assert — domain error code surfaces in the 'title' field
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString()
           .Should().Be("Product.NotFound");
    }

    // ── 409 Conflict — product already deleted ────────────────────────────────

    [Fact]
    public async Task Delete_AlreadyDeletedProduct_Returns409Conflict()
    {
        // Arrange — seed and soft-delete the product once via the API
        var categoryId = await SeedCategoryAsync();
        var productId  = await SeedSoftDeletedProductAsync(categoryId, "DEL-DUPE-001");

        // Act — attempt a second deletion of the same product
        var response = await _client.DeleteAsync(EndpointFor(productId));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AssertProblemDetailsAsync(response, StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task Delete_AlreadyDeletedProduct_ProblemDetails_ContainsAlreadyDeletedCode()
    {
        // Arrange
        var categoryId = await SeedCategoryAsync();
        var productId  = await SeedSoftDeletedProductAsync(categoryId, "DEL-CODE-001");

        // Act
        var response = await _client.DeleteAsync(EndpointFor(productId));

        // Assert — domain error code surfaces in the 'title' field
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString()
           .Should().Be("Product.AlreadyDeleted");
    }

    [Fact]
    public async Task Delete_AlreadyDeletedProduct_DoesNotChangeDeletedAtTimestamp()
    {
        // Arrange — soft-delete the product and record the first DeletedAt value
        var categoryId = await SeedCategoryAsync();
        var productId  = await SeedProductAsync(categoryId, "DEL-TS-001");

        var firstResponse = await _client.DeleteAsync(EndpointFor(productId));
        firstResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        DateTime? firstDeletedAt = null;
        await _factory.SeedAsync(async db =>
        {
            var p = await db.Products
                .IgnoreQueryFilters()
                .FirstAsync(p => p.Id == productId);
            firstDeletedAt = p.DeletedAt;
        });

        // Act — second delete attempt (should be rejected with 409)
        var secondResponse = await _client.DeleteAsync(EndpointFor(productId));
        secondResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Assert — the row's DeletedAt must not have been mutated by the failed
        // second request; the handler returns Conflict before calling Delete().
        await _factory.SeedAsync(async db =>
        {
            var p = await db.Products
                .IgnoreQueryFilters()
                .FirstAsync(p => p.Id == productId);

            p.DeletedAt.Should().Be(firstDeletedAt,
                "a rejected re-delete must not overwrite the original DeletedAt timestamp");
        });
    }
}
