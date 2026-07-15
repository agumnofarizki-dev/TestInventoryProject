using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Dashboard.GetTopMovingProducts;
using InventoryManagement.Application.Features.Inventory.StockIn;
using InventoryManagement.Application.Features.Inventory.StockOut;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/dashboard/top-moving-products</c>.
/// </summary>
public sealed class GetDashboardTopMovingProductsEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/dashboard/top-moving-products";
    private const string StockInUrl   = "/api/v1/inventory/stock-in";
    private const string StockOutUrl  = "/api/v1/inventory/stock-out";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetDashboardTopMovingProductsEndpointTests()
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

    private async Task<Guid> SeedProductAsync(string sku, int initialStock = 200)
    {
        Guid productId = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var category = new Category("Top Cat", null, TestCurrentUser.FixedUserId, DateTime.UtcNow);
            db.Categories.Add(category);
            var product = new Product(
                name: $"Top Product {sku}", description: null,
                sku: Sku.Of(sku), barcode: null,
                price: Money.Of(25m), costPrice: null,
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
    public async Task Get_EmptyDatabase_Returns200WithEmptyList()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?topN=10");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var items = await response.Content
            .ReadFromJsonAsync<List<GetTopMovingProductsResponse>>(JsonOptions);
        items.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_WithTransactions_ReturnsProductsRankedByTotalMovement()
    {
        var productA = await SeedProductAsync("TOP-A-001");
        var productB = await SeedProductAsync("TOP-B-001");

        // Product A: 30 total units moved
        await _client.PostAsJsonAsync(StockInUrl,  new StockInRequest(productA, 20, null, null, null));
        await _client.PostAsJsonAsync(StockOutUrl, new StockOutRequest(productA, 10, null, null));

        // Product B: 15 total units moved
        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productB, 15, null, null, null));

        var response = await _client.GetAsync($"{BaseEndpoint}?topN=10");
        var items    = await response.Content
            .ReadFromJsonAsync<List<GetTopMovingProductsResponse>>(JsonOptions);

        items.Should().HaveCount(2);
        // Product A has 30 total movement vs Product B's 15 — should be first
        items![0].ProductId.Should().Be(productA);
        items[0].TotalMovement.Should().Be(30);
        items[1].ProductId.Should().Be(productB);
        items[1].TotalMovement.Should().Be(15);
    }

    [Fact]
    public async Task Get_Top10_ReturnsAtMostTenProducts()
    {
        var catId = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var cat = new Category("Top10 Cat", null, TestCurrentUser.FixedUserId, DateTime.UtcNow);
            db.Categories.Add(cat);
            catId = cat.Id;
            return Task.CompletedTask;
        });

        // Seed 15 products
        var productIds = new List<Guid>();
        for (var i = 1; i <= 15; i++)
        {
            Guid id = Guid.Empty;
            await _factory.SeedAsync(db =>
            {
                var product = new Product(
                    name: $"Top10 Product {i:D2}", description: null,
                    sku: Sku.Of($"TOP10-{i:D2}"), barcode: null,
                    price: Money.Of(10m), costPrice: null,
                    initialStock: 100, lowStockThreshold: 5,
                    categoryId: catId, supplierId: null,
                    createdBy: TestCurrentUser.FixedUserId, timestamp: DateTime.UtcNow);
                db.Products.Add(product);
                id = product.Id;
                return Task.CompletedTask;
            });
            productIds.Add(id);
        }

        // Record a transaction for each product (different quantities so ranking is deterministic)
        for (var i = 0; i < productIds.Count; i++)
            await _client.PostAsJsonAsync(StockInUrl,
                new StockInRequest(productIds[i], (i + 1) * 10, null, null, null));

        var response = await _client.GetAsync($"{BaseEndpoint}?topN=10");
        var items    = await response.Content
            .ReadFromJsonAsync<List<GetTopMovingProductsResponse>>(JsonOptions);

        items!.Count.Should().Be(10);
    }

    [Fact]
    public async Task Get_Top20_ReturnsAtMostTwentyProducts()
    {
        var productId = await SeedProductAsync("TOP20-001");
        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productId, 50, null, null, null));

        var response = await _client.GetAsync($"{BaseEndpoint}?topN=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var items = await response.Content
            .ReadFromJsonAsync<List<GetTopMovingProductsResponse>>(JsonOptions);
        items!.Count.Should().BeLessOrEqualTo(20);
    }

    [Fact]
    public async Task Get_AggregationFields_AreCorrect()
    {
        var productId = await SeedProductAsync("TOP-AGG-001", initialStock: 100);

        await _client.PostAsJsonAsync(StockInUrl,  new StockInRequest(productId, 30, null, null, null));
        await _client.PostAsJsonAsync(StockOutUrl, new StockOutRequest(productId, 10, null, null));
        await _client.PostAsJsonAsync(StockInUrl,  new StockInRequest(productId, 20, null, null, null));

        var response = await _client.GetAsync($"{BaseEndpoint}?topN=10");
        var items    = await response.Content
            .ReadFromJsonAsync<List<GetTopMovingProductsResponse>>(JsonOptions);

        var item = items!.FirstOrDefault(x => x.ProductId == productId);
        item.Should().NotBeNull();
        item!.TotalStockIn.Should().Be(50);      // 30 + 20
        item.TotalStockOut.Should().Be(10);
        item.TotalMovement.Should().Be(60);       // 30 + 20 + 10
        item.TransactionCount.Should().Be(3);
    }

    [Fact]
    public async Task Get_WithDateRange_FiltersTransactions()
    {
        var productId = await SeedProductAsync("TOP-DATE-001");
        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productId, 100, null, null, null));

        var from = DateTime.UtcNow.AddDays(-1).ToString("o");
        var to   = DateTime.UtcNow.AddDays(1).ToString("o");

        var response = await _client.GetAsync(
            $"{BaseEndpoint}?topN=10&dateFrom={from}&dateTo={to}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var items = await response.Content
            .ReadFromJsonAsync<List<GetTopMovingProductsResponse>>(JsonOptions);
        items!.Should().Contain(x => x.ProductId == productId);
    }

    // ── 422 Validation ────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_ZeroTopN_Returns422()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?topN=0");
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Get_TopNExceedsMax_Returns422()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?topN=51");
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Get_DateFromAfterDateTo_Returns422()
    {
        var from = DateTime.UtcNow.ToString("o");
        var to   = DateTime.UtcNow.AddDays(-1).ToString("o");

        var response = await _client.GetAsync(
            $"{BaseEndpoint}?topN=10&dateFrom={from}&dateTo={to}");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
