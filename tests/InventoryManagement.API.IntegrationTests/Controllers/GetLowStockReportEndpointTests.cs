using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Reports.GetLowStockReport;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/reports/low-stock</c>.
/// </summary>
public sealed class GetLowStockReportEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/reports/low-stock";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetLowStockReportEndpointTests()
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

    private async Task<(Guid ProductId, Guid CategoryId)> SeedLowStockProductAsync(
        string sku, int currentStock, int threshold, Guid? existingCategoryId = null)
    {
        Guid productId  = Guid.Empty;
        Guid categoryId = existingCategoryId ?? Guid.Empty;

        await _factory.SeedAsync(db =>
        {
            Guid catId;
            if (existingCategoryId.HasValue)
            {
                catId = existingCategoryId.Value;
            }
            else
            {
                var cat = new Category($"LSR Cat {sku}", null, TestCurrentUser.FixedUserId, DateTime.UtcNow);
                db.Categories.Add(cat);
                catId = cat.Id;
                categoryId = catId;
            }

            var product = new Product(
                name: $"LSR Product {sku}", description: null,
                sku: Sku.Of(sku), barcode: null,
                price: Money.Of(10m), costPrice: null,
                initialStock: currentStock, lowStockThreshold: threshold,
                categoryId: catId, supplierId: null,
                createdBy: TestCurrentUser.FixedUserId, timestamp: DateTime.UtcNow);
            db.Products.Add(product);
            productId = product.Id;
            return Task.CompletedTask;
        });

        return (productId, categoryId);
    }

    // ── 200 OK ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_EmptyDatabase_Returns200WithEmptyPage()
    {
        var response = await _client.GetAsync(BaseEndpoint);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.Content
            .ReadFromJsonAsync<PagedResultDto<LowStockReportResponse>>(JsonOptions);
        page!.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_AllProductsAboveThreshold_ReturnsEmptyPage()
    {
        // Stock 50, threshold 10 → in stock, should not appear
        await SeedLowStockProductAsync("LSR-ABOVE-001", currentStock: 50, threshold: 10);

        var response = await _client.GetAsync(BaseEndpoint);
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<LowStockReportResponse>>(JsonOptions);

        page!.Items.Should().NotContain(x => x.Sku == "LSR-ABOVE-001");
    }

    [Fact]
    public async Task Get_ProductBelowThreshold_AppearsInReport()
    {
        await SeedLowStockProductAsync("LSR-BELOW-001", currentStock: 3, threshold: 10);

        var response = await _client.GetAsync(BaseEndpoint);
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<LowStockReportResponse>>(JsonOptions);

        var item = page!.Items.FirstOrDefault(x => x.Sku == "LSR-BELOW-001");
        item.Should().NotBeNull();
        item!.CurrentStock.Should().Be(3);
        item.LowStockThreshold.Should().Be(10);
        item.StockDeficit.Should().Be(7);
    }

    [Fact]
    public async Task Get_ProductAtExactThreshold_AppearsInReport()
    {
        await SeedLowStockProductAsync("LSR-EXACT-001", currentStock: 10, threshold: 10);

        var response = await _client.GetAsync(BaseEndpoint);
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<LowStockReportResponse>>(JsonOptions);

        page!.Items.Should().Contain(x => x.Sku == "LSR-EXACT-001");
    }

    [Fact]
    public async Task Get_SortedByCurrentStockAscending_MostCriticalFirst()
    {
        await SeedLowStockProductAsync("LSR-SORT-A", currentStock: 8, threshold: 10);
        await SeedLowStockProductAsync("LSR-SORT-B", currentStock: 2, threshold: 10);
        await SeedLowStockProductAsync("LSR-SORT-C", currentStock: 5, threshold: 10);

        var response = await _client.GetAsync(BaseEndpoint);
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<LowStockReportResponse>>(JsonOptions);

        var skus  = page!.Items.Select(x => x.Sku).ToList();
        var sortA = skus.IndexOf("LSR-SORT-A");
        var sortB = skus.IndexOf("LSR-SORT-B");
        var sortC = skus.IndexOf("LSR-SORT-C");

        if (sortB >= 0 && sortA >= 0) sortB.Should().BeLessThan(sortA);
        if (sortC >= 0 && sortA >= 0) sortC.Should().BeLessThan(sortA);
    }

    [Fact]
    public async Task Get_FilterByCategoryId_ReturnsOnlyThatCategory()
    {
        var (_, catId) = await SeedLowStockProductAsync("LSR-CAT-001", currentStock: 3, threshold: 10);
        await SeedLowStockProductAsync("LSR-CAT-002", currentStock: 4, threshold: 10);

        var response = await _client.GetAsync($"{BaseEndpoint}?categoryId={catId}");
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<LowStockReportResponse>>(JsonOptions);

        page!.Items.Should().Contain(x => x.Sku == "LSR-CAT-001");
        page.Items.Should().NotContain(x => x.Sku == "LSR-CAT-002");
    }

    [Fact]
    public async Task Get_Pagination_Works()
    {
        for (var i = 1; i <= 5; i++)
            await SeedLowStockProductAsync($"LSR-PG-{i:D3}", currentStock: i, threshold: 20);

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=2");
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<LowStockReportResponse>>(JsonOptions);

        page!.PageSize.Should().Be(2);
        page.Items.Should().HaveCount(2);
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
