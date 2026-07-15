using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Reports.GetInventoryMovementReport;
using InventoryManagement.Application.Features.Inventory.StockIn;
using InventoryManagement.Application.Features.Inventory.StockOut;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/reports/inventory-movement</c>.
/// </summary>
public sealed class GetInventoryMovementReportEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/reports/inventory-movement";
    private const string StockInUrl   = "/api/v1/inventory/stock-in";
    private const string StockOutUrl  = "/api/v1/inventory/stock-out";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetInventoryMovementReportEndpointTests()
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

    private async Task<Guid> SeedProductAsync(string sku, int initialStock = 100)
    {
        Guid productId = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var cat = new Category("IMR Cat", null, TestCurrentUser.FixedUserId, DateTime.UtcNow);
            db.Categories.Add(cat);
            var product = new Product(
                name: $"IMR Product {sku}", description: null,
                sku: Sku.Of(sku), barcode: null,
                price: Money.Of(10m), costPrice: null,
                initialStock: initialStock, lowStockThreshold: 5,
                categoryId: cat.Id, supplierId: null,
                createdBy: TestCurrentUser.FixedUserId, timestamp: DateTime.UtcNow);
            db.Products.Add(product);
            productId = product.Id;
            return Task.CompletedTask;
        });
        return productId;
    }

    // ── 200 OK ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_EmptyDatabase_Returns200WithEmptyList()
    {
        var response = await _client.GetAsync(BaseEndpoint);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var items = await response.Content
            .ReadFromJsonAsync<List<InventoryMovementReportResponse>>(JsonOptions);
        items.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_AfterStockInAndOut_ReturnsCorrectAggregation()
    {
        var productId = await SeedProductAsync("IMR-001");

        await _client.PostAsJsonAsync(StockInUrl,  new StockInRequest(productId, 50, null, null, null));
        await _client.PostAsJsonAsync(StockOutUrl, new StockOutRequest(productId, 20, null, null));

        var response = await _client.GetAsync(BaseEndpoint);
        var items    = await response.Content
            .ReadFromJsonAsync<List<InventoryMovementReportResponse>>(JsonOptions);

        var item = items!.FirstOrDefault(x => x.ProductId == productId);
        item.Should().NotBeNull();
        item!.QuantityIn.Should().Be(50);
        item.QuantityOut.Should().Be(20);
        item.Adjustment.Should().Be(0);
    }

    [Fact]
    public async Task Get_FilterByProductId_ReturnsOnlyThatProduct()
    {
        var productA = await SeedProductAsync("IMR-FLT-A");
        var productB = await SeedProductAsync("IMR-FLT-B");

        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productA, 30, null, null, null));
        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productB, 40, null, null, null));

        var response = await _client.GetAsync($"{BaseEndpoint}?productId={productA}");
        var items    = await response.Content
            .ReadFromJsonAsync<List<InventoryMovementReportResponse>>(JsonOptions);

        items!.Should().HaveCount(1);
        items![0].ProductId.Should().Be(productA);
        items[0].QuantityIn.Should().Be(30);
    }

    [Fact]
    public async Task Get_OpeningAndClosingStock_AreCorrect()
    {
        var productId = await SeedProductAsync("IMR-OPEN-001", initialStock: 50);

        await _client.PostAsJsonAsync(StockInUrl,  new StockInRequest(productId, 30, null, null, null));
        await _client.PostAsJsonAsync(StockOutUrl, new StockOutRequest(productId, 10, null, null));

        var response = await _client.GetAsync($"{BaseEndpoint}?productId={productId}");
        var items    = await response.Content
            .ReadFromJsonAsync<List<InventoryMovementReportResponse>>(JsonOptions);

        var item = items!.First(x => x.ProductId == productId);
        // After initial stock of 50, first StockIn: StockBefore=50 → OpeningStock=50
        item.OpeningStock.Should().Be(50);
        // After StockOut of 10: StockAfter = 50 + 30 - 10 = 70 → ClosingStock=70
        item.ClosingStock.Should().Be(70);
    }

    [Fact]
    public async Task Get_FilterByTransactionTypeStockIn_ReturnsOnlyStockIn()
    {
        var productId = await SeedProductAsync("IMR-TYPE-001");

        await _client.PostAsJsonAsync(StockInUrl,  new StockInRequest(productId, 40, null, null, null));
        await _client.PostAsJsonAsync(StockOutUrl, new StockOutRequest(productId, 15, null, null));

        var response = await _client.GetAsync($"{BaseEndpoint}?productId={productId}&transactionType=StockIn");
        var items    = await response.Content
            .ReadFromJsonAsync<List<InventoryMovementReportResponse>>(JsonOptions);

        var item = items!.FirstOrDefault(x => x.ProductId == productId);
        item.Should().NotBeNull();
        item!.QuantityIn.Should().Be(40);
        item.QuantityOut.Should().Be(0);
    }

    [Fact]
    public async Task Get_WithDateRange_FiltersTransactions()
    {
        var productId = await SeedProductAsync("IMR-DATE-001");
        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productId, 25, null, null, null));

        var from = DateTime.UtcNow.AddDays(-1).ToString("o");
        var to   = DateTime.UtcNow.AddDays(1).ToString("o");

        var response = await _client.GetAsync($"{BaseEndpoint}?dateFrom={from}&dateTo={to}");
        var items    = await response.Content
            .ReadFromJsonAsync<List<InventoryMovementReportResponse>>(JsonOptions);

        items!.Should().Contain(x => x.ProductId == productId);
    }

    // ── 422 Validation ────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_InvalidTransactionType_Returns422()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?transactionType=Invalid");
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Get_DateFromAfterDateTo_Returns422()
    {
        var from = DateTime.UtcNow.ToString("o");
        var to   = DateTime.UtcNow.AddDays(-1).ToString("o");

        var response = await _client.GetAsync($"{BaseEndpoint}?dateFrom={from}&dateTo={to}");
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
