using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Dashboard.GetLowStockProducts;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/dashboard/low-stock</c>.
/// </summary>
public sealed class GetDashboardLowStockEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/dashboard/low-stock";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetDashboardLowStockEndpointTests()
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

    private async Task<Guid> SeedCategoryAsync()
    {
        Guid id = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var c = new Category("LowStock Cat", null, TestCurrentUser.FixedUserId, DateTime.UtcNow);
            db.Categories.Add(c);
            id = c.Id;
            return Task.CompletedTask;
        });
        return id;
    }

    private async Task SeedProductAsync(string sku, int stock, int threshold, Guid categoryId)
    {
        await _factory.SeedAsync(db =>
        {
            db.Products.Add(new Product(
                name: $"Product {sku}", description: null,
                sku: Sku.Of(sku), barcode: null,
                price: Money.Of(10m), costPrice: null,
                initialStock: stock, lowStockThreshold: threshold,
                categoryId: categoryId, supplierId: null,
                createdBy: TestCurrentUser.FixedUserId, timestamp: DateTime.UtcNow));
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
            .ReadFromJsonAsync<PagedResultDto<GetLowStockProductsResponse>>(JsonOptions);
        paged!.Items.Should().BeEmpty();
        paged.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Get_NoLowStockProducts_Returns200WithEmptyPage()
    {
        var catId = await SeedCategoryAsync();
        await SeedProductAsync("LS-OK-01", stock: 20, threshold: 5, categoryId: catId);
        await SeedProductAsync("LS-OK-02", stock: 50, threshold: 5, categoryId: catId);

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetLowStockProductsResponse>>(JsonOptions);

        paged!.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_LowStockProducts_ReturnsOnlyBelowThreshold()
    {
        var catId = await SeedCategoryAsync();
        await SeedProductAsync("LS-LOW-01", stock: 2,  threshold: 5, categoryId: catId); // low
        await SeedProductAsync("LS-LOW-02", stock: 5,  threshold: 5, categoryId: catId); // at threshold = low
        await SeedProductAsync("LS-OK-01",  stock: 10, threshold: 5, categoryId: catId); // ok

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetLowStockProductsResponse>>(JsonOptions);

        paged!.Items.Should().HaveCount(2);
        paged.Items.Should().OnlyContain(p => p.CurrentStock <= p.LowStockThreshold);
    }

    [Fact]
    public async Task Get_LowStockProducts_SortedByCurrentStockAscending()
    {
        var catId = await SeedCategoryAsync();
        await SeedProductAsync("LS-SORT-03", stock: 4, threshold: 10, categoryId: catId);
        await SeedProductAsync("LS-SORT-01", stock: 1, threshold: 10, categoryId: catId);
        await SeedProductAsync("LS-SORT-02", stock: 2, threshold: 10, categoryId: catId);

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetLowStockProductsResponse>>(JsonOptions);

        paged!.Items.Select(p => p.CurrentStock).Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task Get_LowStockProducts_StockDeficitIsCorrect()
    {
        var catId = await SeedCategoryAsync();
        await SeedProductAsync("LS-DEF-01", stock: 3, threshold: 10, categoryId: catId);

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetLowStockProductsResponse>>(JsonOptions);

        paged!.Items.Should().ContainSingle(p => p.Sku == "LS-DEF-01" && p.StockDeficit == 7);
    }

    [Fact]
    public async Task Get_PaginationMetadataIsCorrect()
    {
        var catId = await SeedCategoryAsync();
        for (var i = 1; i <= 5; i++)
            await SeedProductAsync($"LS-PAG-{i:D2}", stock: i, threshold: 10, categoryId: catId);

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=3");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetLowStockProductsResponse>>(JsonOptions);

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
