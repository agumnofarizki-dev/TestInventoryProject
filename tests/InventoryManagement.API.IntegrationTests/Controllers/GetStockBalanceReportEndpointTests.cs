using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Reports.GetStockBalanceReport;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/reports/stock-balance</c>.
/// </summary>
public sealed class GetStockBalanceReportEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/reports/stock-balance";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetStockBalanceReportEndpointTests()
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
        List<T> Items, int TotalCount, int Page, int PageSize, int TotalPages,
        bool HasPreviousPage, bool HasNextPage);

    private async Task<Guid> SeedProductAsync(
        string sku, string categoryName, int initialStock, int lowStockThreshold,
        Guid? categoryId = null, Guid? supplierId = null)
    {
        Guid productId = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            Guid catId;
            if (categoryId.HasValue)
            {
                catId = categoryId.Value;
            }
            else
            {
                var cat = new Category(categoryName, null, TestCurrentUser.FixedUserId, DateTime.UtcNow);
                db.Categories.Add(cat);
                catId = cat.Id;
            }

            var product = new Product(
                name: $"SBR Product {sku}", description: null,
                sku: Sku.Of(sku), barcode: null,
                price: Money.Of(15m), costPrice: null,
                initialStock: initialStock, lowStockThreshold: lowStockThreshold,
                categoryId: catId, supplierId: supplierId,
                createdBy: TestCurrentUser.FixedUserId, timestamp: DateTime.UtcNow);
            db.Products.Add(product);
            productId = product.Id;
            return Task.CompletedTask;
        });
        return productId;
    }

    // ── 200 OK ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_EmptyDatabase_Returns200WithEmptyPage()
    {
        var response = await _client.GetAsync(BaseEndpoint);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.Content
            .ReadFromJsonAsync<PagedResultDto<StockBalanceReportResponse>>(JsonOptions);
        page!.Items.Should().BeEmpty();
        page.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Get_WithProducts_ReturnsAllProducts()
    {
        await SeedProductAsync("SBR-001", "Electronics", initialStock: 50, lowStockThreshold: 10);
        await SeedProductAsync("SBR-002", "Clothing",    initialStock: 5,  lowStockThreshold: 10);

        var response = await _client.GetAsync(BaseEndpoint);
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<StockBalanceReportResponse>>(JsonOptions);

        page!.TotalCount.Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task Get_StockStatusInStock_CorrectForHighStock()
    {
        await SeedProductAsync("SBR-STATUS-IN", "Test Cat", initialStock: 100, lowStockThreshold: 10);

        var response = await _client.GetAsync(BaseEndpoint);
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<StockBalanceReportResponse>>(JsonOptions);

        var item = page!.Items.FirstOrDefault(x => x.Sku == "SBR-STATUS-IN");
        item.Should().NotBeNull();
        item!.StockStatus.Should().Be("In Stock");
        item.CurrentStock.Should().Be(100);
        item.MinimumStock.Should().Be(10);
    }

    [Fact]
    public async Task Get_StockStatusLowStock_CorrectForLowStock()
    {
        await SeedProductAsync("SBR-STATUS-LOW", "Test Cat", initialStock: 5, lowStockThreshold: 10);

        var response = await _client.GetAsync(BaseEndpoint);
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<StockBalanceReportResponse>>(JsonOptions);

        var item = page!.Items.FirstOrDefault(x => x.Sku == "SBR-STATUS-LOW");
        item.Should().NotBeNull();
        item!.StockStatus.Should().Be("Low Stock");
    }

    [Fact]
    public async Task Get_StockStatusOutOfStock_CorrectForZeroStock()
    {
        await SeedProductAsync("SBR-STATUS-OUT", "Test Cat", initialStock: 0, lowStockThreshold: 5);

        var response = await _client.GetAsync(BaseEndpoint);
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<StockBalanceReportResponse>>(JsonOptions);

        var item = page!.Items.FirstOrDefault(x => x.Sku == "SBR-STATUS-OUT");
        item.Should().NotBeNull();
        item!.StockStatus.Should().Be("Out of Stock");
    }

    [Fact]
    public async Task Get_CategoryNamePopulated_WhenCategoryExists()
    {
        Guid catId = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var cat = new Category("Electronics-SBR", null, TestCurrentUser.FixedUserId, DateTime.UtcNow);
            db.Categories.Add(cat);
            catId = cat.Id;
            return Task.CompletedTask;
        });
        await SeedProductAsync("SBR-CAT-001", "Electronics-SBR", initialStock: 10, lowStockThreshold: 2, categoryId: catId);

        var response = await _client.GetAsync(BaseEndpoint);
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<StockBalanceReportResponse>>(JsonOptions);

        var item = page!.Items.FirstOrDefault(x => x.Sku == "SBR-CAT-001");
        item.Should().NotBeNull();
        item!.CategoryName.Should().Be("Electronics-SBR");
    }

    [Fact]
    public async Task Get_Pagination_SecondPageReturnsCorrectItems()
    {
        for (var i = 1; i <= 5; i++)
            await SeedProductAsync($"SBR-PG-{i:D3}", "Page Cat", initialStock: 10, lowStockThreshold: 2);

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=2&pageSize=2");
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<StockBalanceReportResponse>>(JsonOptions);

        page!.Page.Should().Be(2);
        page.PageSize.Should().Be(2);
        page.TotalPages.Should().BeGreaterThanOrEqualTo(3);
    }

    // ── 422 Validation ────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_PageNumberZero_Returns422()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=0");
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Get_PageSizeExceedsMax_Returns422()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?pageSize=101");
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
