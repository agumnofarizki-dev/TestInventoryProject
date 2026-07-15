using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Inventory.GetCurrentStock;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.Enums;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/inventory/current-stock</c>.
/// </summary>
public sealed class GetCurrentStockEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/inventory/current-stock";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetCurrentStockEndpointTests()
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

    private sealed record PagedResultDto<T>(
        List<T> Items, int TotalCount, int Page, int PageSize,
        int TotalPages, bool HasPreviousPage, bool HasNextPage);

    private async Task SeedProductsAsync(IEnumerable<(string sku, int stock)> products)
    {
        await _factory.SeedAsync(db =>
        {
            var category = new Category(
                name:      "Current Stock Category",
                description: null,
                createdBy: TestCurrentUser.FixedUserId,
                timestamp: DateTime.UtcNow);
            db.Categories.Add(category);

            foreach (var (sku, stock) in products)
            {
                db.Products.Add(new Product(
                    name:              $"Product {sku}",
                    description:       null,
                    sku:               Sku.Of(sku),
                    barcode:           null,
                    price:             Money.Of(10m),
                    costPrice:         null,
                    initialStock:      stock,
                    lowStockThreshold: 5,
                    categoryId:        category.Id,
                    supplierId:        null,
                    createdBy:         TestCurrentUser.FixedUserId,
                    timestamp:         DateTime.UtcNow));
            }

            return Task.CompletedTask;
        });
    }

    // ── 200 OK ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_EmptyDatabase_Returns200WithEmptyPage()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var paged = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetCurrentStockResponse>>(JsonOptions);
        paged!.Items.Should().BeEmpty();
        paged.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Get_SeededProducts_Returns200WithItems()
    {
        await SeedProductsAsync(new[]
        {
            ("CS-PROD-001", 10),
            ("CS-PROD-002", 25),
        });

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var paged = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetCurrentStockResponse>>(JsonOptions);
        paged!.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task Get_Products_SortedByNameAscending()
    {
        await SeedProductsAsync(new[]
        {
            ("CS-Z-001", 5),
            ("CS-A-001", 15),
            ("CS-M-001", 0),
        });

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetCurrentStockResponse>>(JsonOptions);

        paged!.Items.Select(p => p.Name).Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task Get_Products_CurrentStockIsCorrect()
    {
        await SeedProductsAsync(new[]
        {
            ("CS-STOCK-001", 42),
        });

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetCurrentStockResponse>>(JsonOptions);

        paged!.Items.Should().ContainSingle(p => p.Sku == "CS-STOCK-001" && p.CurrentStock == 42);
    }

    [Fact]
    public async Task Get_Products_IsLowStockFlag()
    {
        await SeedProductsAsync(new[]
        {
            ("CS-LOW-001", 2),    // stock (2) <= threshold (5) → low stock
            ("CS-HIGH-001", 100), // stock (100) > threshold (5) → not low
        });

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetCurrentStockResponse>>(JsonOptions);

        paged!.Items.Should().Contain(p => p.Sku == "CS-LOW-001"  && p.IsLowStock == true);
        paged.Items.Should().Contain(p => p.Sku == "CS-HIGH-001" && p.IsLowStock == false);
    }

    [Fact]
    public async Task Get_PaginationMetadataIsCorrect()
    {
        await SeedProductsAsync(Enumerable.Range(1, 5)
            .Select(i => ($"CS-PAG-{i:D2}", i * 10)));

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=3");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetCurrentStockResponse>>(JsonOptions);

        paged!.TotalCount.Should().Be(5);
        paged.Page.Should().Be(1);
        paged.PageSize.Should().Be(3);
        paged.TotalPages.Should().Be(2);
        paged.Items.Should().HaveCount(3);
    }

    // ── 422 Validation ────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_InvalidPageSize_Returns422()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=0");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Get_PageSizeExceedsMax_Returns422()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=101");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
