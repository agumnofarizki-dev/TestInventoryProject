using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Dashboard.GetRecentTransactions;
using InventoryManagement.Application.Features.Inventory.StockIn;
using InventoryManagement.Application.Features.Inventory.StockOut;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/dashboard/recent-transactions</c>.
/// </summary>
public sealed class GetDashboardRecentTransactionsEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/dashboard/recent-transactions";
    private const string StockInUrl   = "/api/v1/inventory/stock-in";
    private const string StockOutUrl  = "/api/v1/inventory/stock-out";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetDashboardRecentTransactionsEndpointTests()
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

    private async Task<Guid> SeedProductAsync(string sku, int initialStock = 50)
    {
        Guid productId = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var category = new Category("Recent Txn Cat", null, TestCurrentUser.FixedUserId, DateTime.UtcNow);
            db.Categories.Add(category);
            var product = new Product(
                name: $"Recent Product {sku}", description: null,
                sku: Sku.Of(sku), barcode: null,
                price: Money.Of(20m), costPrice: null,
                initialStock: initialStock, lowStockThreshold: 5,
                categoryId: category.Id, supplierId: null,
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
        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=10");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var paged = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetRecentTransactionsResponse>>(JsonOptions);
        paged!.Items.Should().BeEmpty();
        paged.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Get_AfterStockIn_ReturnsTransactionInResults()
    {
        var productId = await SeedProductAsync("RECENT-001");
        await _client.PostAsJsonAsync(StockInUrl,
            new StockInRequest(productId, 10, null, "REF-001", null));

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=10");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetRecentTransactionsResponse>>(JsonOptions);

        paged!.Items.Should().Contain(t =>
            t.ProductId == productId && t.TransactionType == "StockIn" && t.Quantity == 10);
    }

    [Fact]
    public async Task Get_AfterStockOut_ReturnsTransactionInResults()
    {
        var productId = await SeedProductAsync("RECENT-002", initialStock: 30);
        await _client.PostAsJsonAsync(StockOutUrl,
            new StockOutRequest(productId, 5, "SO-001", null));

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=10");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetRecentTransactionsResponse>>(JsonOptions);

        paged!.Items.Should().Contain(t =>
            t.ProductId == productId && t.TransactionType == "StockOut" && t.Quantity == 5);
    }

    [Fact]
    public async Task Get_MultipleTransactions_SortedNewestFirst()
    {
        var productId = await SeedProductAsync("RECENT-SORT-001");
        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productId, 5, null, null, null));
        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productId, 8, null, null, null));

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetRecentTransactionsResponse>>(JsonOptions);

        var txns = paged!.Items.Where(t => t.ProductId == productId).ToList();
        txns.Should().HaveCountGreaterOrEqualTo(2);
        txns[0].TransactionDate.Should().BeOnOrAfter(txns[1].TransactionDate);
    }

    [Fact]
    public async Task Get_Pagination_ReturnsCorrectPage()
    {
        var productId = await SeedProductAsync("RECENT-PAG-001");
        for (var i = 0; i < 5; i++)
            await _client.PostAsJsonAsync(StockInUrl,
                new StockInRequest(productId, i + 1, null, null, null));

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=3");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetRecentTransactionsResponse>>(JsonOptions);

        paged!.TotalCount.Should().Be(5);
        paged.Items.Should().HaveCount(3);
    }

    // ── 422 Validation ────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_InvalidPageSize_Returns422()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=0");
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
