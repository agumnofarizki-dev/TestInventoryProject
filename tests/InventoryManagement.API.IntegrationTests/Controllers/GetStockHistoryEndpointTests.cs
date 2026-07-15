using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Inventory.GetStockHistory;
using InventoryManagement.Application.Features.Inventory.StockIn;
using InventoryManagement.Application.Features.Inventory.StockOut;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/inventory/history</c>.
/// </summary>
public sealed class GetStockHistoryEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint  = "/api/v1/inventory/history";
    private const string StockInUrl    = "/api/v1/inventory/stock-in";
    private const string StockOutUrl   = "/api/v1/inventory/stock-out";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetStockHistoryEndpointTests()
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
            var category = new Category(
                name:      "History Category",
                description: null,
                createdBy: TestCurrentUser.FixedUserId,
                timestamp: DateTime.UtcNow);
            db.Categories.Add(category);

            var product = new Product(
                name:              $"History Product {sku}",
                description:       null,
                sku:               Sku.Of(sku),
                barcode:           null,
                price:             Money.Of(20m),
                costPrice:         null,
                initialStock:      initialStock,
                lowStockThreshold: 5,
                categoryId:        category.Id,
                supplierId:        null,
                createdBy:         TestCurrentUser.FixedUserId,
                timestamp:         DateTime.UtcNow);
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
        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var paged = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetStockHistoryResponse>>(JsonOptions);
        paged!.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_AfterStockIn_ReturnsTransactionInHistory()
    {
        var productId = await SeedProductAsync("HIST-001");

        await _client.PostAsJsonAsync(StockInUrl,
            new StockInRequest(productId, 10, null, "REF-IN-01", null));

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetStockHistoryResponse>>(JsonOptions);

        paged!.Items.Should().Contain(t =>
            t.ProductId == productId && t.Type == "StockIn" && t.Quantity == 10);
    }

    [Fact]
    public async Task Get_AfterStockOut_ReturnsTransactionInHistory()
    {
        var productId = await SeedProductAsync("HIST-002", initialStock: 30);

        await _client.PostAsJsonAsync(StockOutUrl,
            new StockOutRequest(productId, 5, "SO-HIST-01", null));

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetStockHistoryResponse>>(JsonOptions);

        paged!.Items.Should().Contain(t =>
            t.ProductId == productId && t.Type == "StockOut" && t.Quantity == 5);
    }

    [Fact]
    public async Task Get_FilterByProductId_ReturnsOnlyMatchingTransactions()
    {
        var productA = await SeedProductAsync("HIST-PA-001");
        var productB = await SeedProductAsync("HIST-PB-001");

        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productA, 5, null, null, null));
        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productB, 8, null, null, null));

        var response = await _client.GetAsync($"{BaseEndpoint}?productId={productA}&pageNumber=1&pageSize=20");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetStockHistoryResponse>>(JsonOptions);

        paged!.Items.Should().OnlyContain(t => t.ProductId == productA);
    }

    [Fact]
    public async Task Get_FilterByTransactionType_ReturnsOnlyMatchingType()
    {
        var productId = await SeedProductAsync("HIST-TYPE-001", initialStock: 50);

        await _client.PostAsJsonAsync(StockInUrl,  new StockInRequest(productId, 10, null, null, null));
        await _client.PostAsJsonAsync(StockOutUrl, new StockOutRequest(productId, 3, null, null));

        var response = await _client.GetAsync($"{BaseEndpoint}?transactionType=StockIn&pageNumber=1&pageSize=20");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetStockHistoryResponse>>(JsonOptions);

        paged!.Items.Should().OnlyContain(t => t.Type == "StockIn");
    }

    [Fact]
    public async Task Get_MultipleTransactions_SortedNewestFirst()
    {
        var productId = await SeedProductAsync("HIST-SORT-001");

        // Two separate stock-ins — history must order newest first.
        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productId, 5, null, null, null));
        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productId, 3, null, null, null));

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");
        var paged    = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetStockHistoryResponse>>(JsonOptions);

        // Newest (quantity=3) must appear before oldest (quantity=5) in the results.
        var productTxns = paged!.Items.Where(t => t.ProductId == productId).ToList();
        productTxns.Should().HaveCountGreaterOrEqualTo(2);
        productTxns[0].TransactionDate.Should().BeOnOrAfter(productTxns[1].TransactionDate);
    }

    // ── 422 Validation ────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_InvalidTransactionType_Returns422()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?transactionType=Transfer&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Get_DateFromAfterDateTo_Returns422()
    {
        var from = DateTime.UtcNow.ToString("o");
        var to   = DateTime.UtcNow.AddDays(-1).ToString("o");

        var response = await _client.GetAsync($"{BaseEndpoint}?dateFrom={from}&dateTo={to}&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Get_InvalidPageSize_Returns422()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=0");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
