using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Inventory.StockIn;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>POST /api/v1/inventory/stock-in</c>.
/// </summary>
public sealed class StockInEndpointTests : IAsyncLifetime
{
    private const string Endpoint = "/api/v1/inventory/stock-in";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public StockInEndpointTests()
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

    private async Task<Guid> SeedProductAsync(string sku, int initialStock = 0)
    {
        Guid productId = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var category = new Category(
                name:      "Stock Test Category",
                description: null,
                createdBy: TestCurrentUser.FixedUserId,
                timestamp: DateTime.UtcNow);
            db.Categories.Add(category);

            var product = new Product(
                name:              "Stock Test Product",
                description:       null,
                sku:               Sku.Of(sku),
                barcode:           null,
                price:             Money.Of(50m),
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
    public async Task Post_ValidRequest_Returns200AndUpdatesStock()
    {
        var productId = await SeedProductAsync("STOCKIN-001");

        var request = new StockInRequest(
            ProductId: productId, Quantity: 20, SupplierId: null,
            ReferenceNumber: "PO-001", Notes: "Initial delivery");

        var response = await _client.PostAsJsonAsync(Endpoint, request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<StockInResponse>(JsonOptions);
        body!.ProductId.Should().Be(productId);
        body.Quantity.Should().Be(20);
        body.StockBefore.Should().Be(0);
        body.StockAfter.Should().Be(20);
        body.TransactionId.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task Post_MultipleStockIns_AccumulatesStock()
    {
        var productId = await SeedProductAsync("STOCKIN-002");

        await _client.PostAsJsonAsync(Endpoint,
            new StockInRequest(productId, 10, null, null, null));
        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockInRequest(productId, 15, null, null, null));

        var body = await response.Content.ReadFromJsonAsync<StockInResponse>(JsonOptions);
        body!.StockBefore.Should().Be(10);
        body.StockAfter.Should().Be(25);
    }

    [Fact]
    public async Task Post_WithSupplierId_Returns200()
    {
        var productId  = await SeedProductAsync("STOCKIN-003");
        var supplierId = Guid.NewGuid();

        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockInRequest(productId, 5, supplierId, "REF-999", null));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ── 404 Not Found ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Post_UnknownProductId_Returns404()
    {
        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockInRequest(Guid.NewGuid(), 10, null, null, null));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ── 422 Validation ────────────────────────────────────────────────────────

    [Fact]
    public async Task Post_ZeroQuantity_Returns422()
    {
        var productId = await SeedProductAsync("STOCKIN-004");

        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockInRequest(productId, 0, null, null, null));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Post_NegativeQuantity_Returns422()
    {
        var productId = await SeedProductAsync("STOCKIN-005");

        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockInRequest(productId, -5, null, null, null));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Post_EmptyProductId_Returns422()
    {
        var response = await _client.PostAsJsonAsync(Endpoint,
            new StockInRequest(Guid.Empty, 10, null, null, null));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
