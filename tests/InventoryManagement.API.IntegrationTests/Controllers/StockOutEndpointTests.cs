using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Inventory.StockOut;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>POST /api/v1/inventory/stock-out</c>.
/// </summary>
public sealed class StockOutEndpointTests : IAsyncLifetime
{
    private const string Endpoint    = "/api/v1/inventory/stock-out";
    private const string StockInUrl  = "/api/v1/inventory/stock-in";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public StockOutEndpointTests()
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

    private async Task<Guid> SeedProductAsync(string sku, int initialStock)
    {
        Guid productId = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var category = new Category(
                name:      "StockOut Category",
                description: null,
                createdBy: TestCurrentUser.FixedUserId,
                timestamp: DateTime.UtcNow);
            db.Categories.Add(category);

            var product = new Product(
                name:              "StockOut Product",
                description:       null,
                sku:               Sku.Of(sku),
                barcode:           null,
                price:             Money.Of(75m),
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
    public async Task Post_ValidRequest_Returns200AndDecreasesStock()
    {
        var productId = await SeedProductAsync("STOCKOUT-001", initialStock: 30);

        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockOutRequest(productId, 10, "SO-001", null));

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<StockOutResponse>(JsonOptions);
        body!.Quantity.Should().Be(10);
        body.StockBefore.Should().Be(30);
        body.StockAfter.Should().Be(20);
    }

    [Fact]
    public async Task Post_ExactAvailableStock_Returns200AndZeroStock()
    {
        var productId = await SeedProductAsync("STOCKOUT-002", initialStock: 15);

        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockOutRequest(productId, 15, null, null));

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<StockOutResponse>(JsonOptions);
        body!.StockAfter.Should().Be(0);
    }

    // ── 422 Insufficient Stock ────────────────────────────────────────────────

    [Fact]
    public async Task Post_QuantityExceedsStock_Returns422()
    {
        var productId = await SeedProductAsync("STOCKOUT-003", initialStock: 5);

        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockOutRequest(productId, 10, null, null));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Post_ZeroStock_StockOut_Returns422()
    {
        var productId = await SeedProductAsync("STOCKOUT-004", initialStock: 0);

        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockOutRequest(productId, 1, null, null));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    // ── 404 Not Found ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Post_UnknownProductId_Returns404()
    {
        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockOutRequest(Guid.NewGuid(), 5, null, null));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ── 422 Validation ────────────────────────────────────────────────────────

    [Fact]
    public async Task Post_ZeroQuantity_Returns422()
    {
        var productId = await SeedProductAsync("STOCKOUT-005", initialStock: 20);

        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockOutRequest(productId, 0, null, null));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Post_NegativeQuantity_Returns422()
    {
        var productId = await SeedProductAsync("STOCKOUT-006", initialStock: 20);

        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockOutRequest(productId, -3, null, null));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
