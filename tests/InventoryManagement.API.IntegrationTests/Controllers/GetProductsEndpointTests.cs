using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;
using InventoryManagement.Application.Features.Product.GetProducts;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/products</c>.
///
/// Each test method receives its own <see cref="RealPipelineWebApplicationFactory"/>
/// (and therefore its own isolated EF Core InMemory database) via
/// <see cref="IAsyncLifetime"/> — no shared state between tests.
///
/// Naming convention: <c>Get_&lt;Scenario&gt;_Returns&lt;ExpectedStatus&gt;</c>
/// </summary>
public sealed class GetProductsEndpointTests : IAsyncLifetime
{
    private const string Endpoint = "/api/v1/products";

    // Created fresh per test method (xUnit creates a new class instance per test).
    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetProductsEndpointTests()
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

    // ── JSON deserialization helpers ───────────────────────────────────────────

    /// <summary>Case-insensitive options to match the API's camelCase serialisation.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Local mirror of <c>PagedResult&lt;T&gt;</c> with public settable state so
    /// <c>System.Text.Json</c> can deserialise it (the production type has a private
    /// constructor and read-only properties).
    /// </summary>
    private sealed record PagedResultDto<T>(
        List<T>  Items,
        int      TotalCount,
        int      Page,
        int      PageSize,
        int      TotalPages,
        bool     HasPreviousPage,
        bool     HasNextPage
    );

    private async Task<PagedResultDto<GetProductsResponse>> ReadPagedResultAsync(
        HttpResponseMessage response)
    {
        var dto = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetProductsResponse>>(JsonOptions);
        return dto!;
    }

    // ── Seed helpers ──────────────────────────────────────────────────────────

    private async Task<Guid> SeedCategoryAsync()
    {
        Guid id = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var category = new Category(
                name:        "Test Category",
                description: null,
                createdBy:   TestCurrentUser.FixedUserId,
                timestamp:   DateTime.UtcNow);
            db.Categories.Add(category);
            id = category.Id;
            return Task.CompletedTask;
        });
        return id;
    }

    /// <summary>
    /// Seeds <paramref name="count"/> products named "Product 01", "Product 02", …
    /// in alphabetical (and therefore sort) order.
    /// </summary>
    private async Task SeedProductsAsync(Guid categoryId, int count)
    {
        await _factory.SeedAsync(db =>
        {
            for (var i = 1; i <= count; i++)
            {
                db.Products.Add(new Product(
                    name:              $"Product {i:D2}",
                    description:       null,
                    sku:               Sku.Of($"SKU-{i:D4}"),
                    barcode:           null,
                    price:             Money.Of(10m),
                    costPrice:         Money.Of(5m),
                    initialStock:      0,
                    lowStockThreshold: 5,
                    categoryId:        categoryId,
                    supplierId:        null,
                    createdBy:         TestCurrentUser.FixedUserId,
                    timestamp:         DateTime.UtcNow));
            }
            return Task.CompletedTask;
        });
    }

    // ── Tests ─────────────────────────────────────────────────────────────────

    /// <summary>No products exist → empty items list with zeroed metadata.</summary>
    [Fact]
    public async Task Get_EmptyDatabase_Returns200WithEmptyPage()
    {
        // Act
        var response = await _client.GetAsync($"{Endpoint}?pageNumber=1&pageSize=20");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await ReadPagedResultAsync(response);
        body.Items.Should().BeEmpty();
        body.TotalCount.Should().Be(0);
        body.TotalPages.Should().Be(0);
        body.HasNextPage.Should().BeFalse();
        body.HasPreviousPage.Should().BeFalse();
    }

    /// <summary>All products fit on a single page → full list with sorted names.</summary>
    [Fact]
    public async Task Get_AllProductsFitOnOnePage_Returns200WithAllItemsSortedByName()
    {
        // Arrange — 3 products, page big enough to hold all
        var categoryId = await SeedCategoryAsync();
        await SeedProductsAsync(categoryId, count: 3);

        // Act
        var response = await _client.GetAsync($"{Endpoint}?pageNumber=1&pageSize=20");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await ReadPagedResultAsync(response);
        body.TotalCount.Should().Be(3);
        body.Page.Should().Be(1);
        body.PageSize.Should().Be(20);
        body.TotalPages.Should().Be(1);
        body.HasPreviousPage.Should().BeFalse();
        body.HasNextPage.Should().BeFalse();
        body.Items.Should().HaveCount(3);

        // Products sorted by Name ASC: "Product 01" < "Product 02" < "Product 03"
        body.Items[0].Name.Should().Be("Product 01");
        body.Items[1].Name.Should().Be("Product 02");
        body.Items[2].Name.Should().Be("Product 03");
    }

    /// <summary>First page of a multi-page result → correct subset and metadata.</summary>
    [Fact]
    public async Task Get_FirstPage_Returns200WithSubsetAndCorrectPaginationMetadata()
    {
        // Arrange — 5 products, page size 2 → 3 pages
        var categoryId = await SeedCategoryAsync();
        await SeedProductsAsync(categoryId, count: 5);

        // Act
        var response = await _client.GetAsync($"{Endpoint}?pageNumber=1&pageSize=2");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await ReadPagedResultAsync(response);
        body.TotalCount.Should().Be(5);
        body.Page.Should().Be(1);
        body.PageSize.Should().Be(2);
        body.TotalPages.Should().Be(3);
        body.HasPreviousPage.Should().BeFalse();
        body.HasNextPage.Should().BeTrue();
        body.Items.Should().HaveCount(2);
        body.Items[0].Name.Should().Be("Product 01");
        body.Items[1].Name.Should().Be("Product 02");
    }

    /// <summary>Second page of a multi-page result → middle subset and correct flags.</summary>
    [Fact]
    public async Task Get_SecondPage_Returns200WithMiddleSubset()
    {
        // Arrange — 5 products, page size 2
        var categoryId = await SeedCategoryAsync();
        await SeedProductsAsync(categoryId, count: 5);

        // Act
        var response = await _client.GetAsync($"{Endpoint}?pageNumber=2&pageSize=2");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await ReadPagedResultAsync(response);
        body.TotalCount.Should().Be(5);
        body.Page.Should().Be(2);
        body.TotalPages.Should().Be(3);
        body.HasPreviousPage.Should().BeTrue();
        body.HasNextPage.Should().BeTrue();
        body.Items.Should().HaveCount(2);
        body.Items[0].Name.Should().Be("Product 03");
        body.Items[1].Name.Should().Be("Product 04");
    }

    /// <summary>Page beyond the last page → empty items list, metadata still valid.</summary>
    [Fact]
    public async Task Get_PageBeyondLastPage_Returns200WithEmptyItems()
    {
        // Arrange — 2 products, page size 2 → 1 total page; request page 5
        var categoryId = await SeedCategoryAsync();
        await SeedProductsAsync(categoryId, count: 2);

        // Act
        var response = await _client.GetAsync($"{Endpoint}?pageNumber=5&pageSize=2");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await ReadPagedResultAsync(response);
        body.TotalCount.Should().Be(2);
        body.Page.Should().Be(5);
        body.TotalPages.Should().Be(1);
        body.HasNextPage.Should().BeFalse();
        body.Items.Should().BeEmpty();
    }

    /// <summary>pageNumber=0 violates the validator → 422 Unprocessable Entity.</summary>
    [Fact]
    public async Task Get_ZeroPageNumber_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync($"{Endpoint}?pageNumber=0&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    /// <summary>pageSize=0 violates the validator → 422 Unprocessable Entity.</summary>
    [Fact]
    public async Task Get_ZeroPageSize_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync($"{Endpoint}?pageNumber=1&pageSize=0");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
