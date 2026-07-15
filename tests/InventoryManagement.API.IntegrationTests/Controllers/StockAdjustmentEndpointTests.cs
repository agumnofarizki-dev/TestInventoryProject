using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Inventory.StockAdjustment;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>POST /api/v1/inventory/adjustment</c>.
/// </summary>
public sealed class StockAdjustmentEndpointTests : IAsyncLifetime
{
    private const string Endpoint = "/api/v1/inventory/adjustment";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public StockAdjustmentEndpointTests()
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
                name:      "Adjustment Category",
                description: null,
                createdBy: TestCurrentUser.FixedUserId,
                timestamp: DateTime.UtcNow);
            db.Categories.Add(category);

            var product = new Product(
                name:              "Adjustment Product",
                description:       null,
                sku:               Sku.Of(sku),
                barcode:           null,
                price:             Money.Of(30m),
                costPrice:         null,
                initialStock:      initialStock,
                lowStockThreshold: 2,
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

    // ── 200 OK — Increase ─────────────────────────────────────────────────────

    [Fact]
    public async Task Post_IncreaseAdjustment_Returns200AndIncreasesStock()
    {
        var productId = await SeedProductAsync("ADJ-001", initialStock: 10);

        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockAdjustmentRequest(productId, 5, IsIncrease: true, "Stock count correction"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<StockAdjustmentResponse>(JsonOptions);
        body!.StockBefore.Should().Be(10);
        body.StockAfter.Should().Be(15);
        body.TransactionType.Should().Be("StockIn");
    }

    // ── 200 OK — Decrease ─────────────────────────────────────────────────────

    [Fact]
    public async Task Post_DecreaseAdjustment_Returns200AndDecreasesStock()
    {
        var productId = await SeedProductAsync("ADJ-002", initialStock: 20);

        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockAdjustmentRequest(productId, 3, IsIncrease: false, "Damaged items removed"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<StockAdjustmentResponse>(JsonOptions);
        body!.StockBefore.Should().Be(20);
        body.StockAfter.Should().Be(17);
        body.TransactionType.Should().Be("StockOut");
    }

    // ── 422 Insufficient Stock ────────────────────────────────────────────────

    [Fact]
    public async Task Post_DecreaseExceedsStock_Returns422()
    {
        var productId = await SeedProductAsync("ADJ-003", initialStock: 5);

        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockAdjustmentRequest(productId, 10, IsIncrease: false, "Write-off exceeds stock"));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    // ── 404 Not Found ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Post_UnknownProductId_Returns404()
    {
        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockAdjustmentRequest(Guid.NewGuid(), 5, IsIncrease: true, "Unknown product"));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ── 422 Validation ────────────────────────────────────────────────────────

    [Fact]
    public async Task Post_EmptyReason_Returns422()
    {
        var productId = await SeedProductAsync("ADJ-004", initialStock: 10);

        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockAdjustmentRequest(productId, 5, IsIncrease: true, ""));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Post_ZeroQuantity_Returns422()
    {
        var productId = await SeedProductAsync("ADJ-005", initialStock: 10);

        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockAdjustmentRequest(productId, 0, IsIncrease: true, "Valid reason"));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
