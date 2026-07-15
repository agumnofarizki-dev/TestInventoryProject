using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Dashboard.GetInventoryMovement;
using InventoryManagement.Application.Features.Inventory.StockIn;
using InventoryManagement.Application.Features.Inventory.StockOut;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/dashboard/inventory-movement</c>.
/// </summary>
public sealed class GetDashboardInventoryMovementEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/dashboard/inventory-movement";
    private const string StockInUrl   = "/api/v1/inventory/stock-in";
    private const string StockOutUrl  = "/api/v1/inventory/stock-out";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetDashboardInventoryMovementEndpointTests()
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
            var category = new Category("Movement Cat", null, TestCurrentUser.FixedUserId, DateTime.UtcNow);
            db.Categories.Add(category);
            var product = new Product(
                name: $"Movement Product {sku}", description: null,
                sku: Sku.Of(sku), barcode: null,
                price: Money.Of(15m), costPrice: null,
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
    public async Task Get_EmptyDatabase_Returns200WithNoDataPoints()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?period=Monthly");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content
            .ReadFromJsonAsync<GetInventoryMovementResponse>(JsonOptions);
        body!.DataPoints.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_Daily_ReturnsDataPoints()
    {
        var productId = await SeedProductAsync("MOV-D-001");
        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productId, 10, null, null, null));
        await _client.PostAsJsonAsync(StockOutUrl, new StockOutRequest(productId, 3, null, null));

        var response = await _client.GetAsync($"{BaseEndpoint}?period=Daily");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content
            .ReadFromJsonAsync<GetInventoryMovementResponse>(JsonOptions);
        body!.Period.Should().Be("Daily");
        body.DataPoints.Should().NotBeEmpty();
        body.DataPoints.Should().OnlyContain(d => d.TransactionCount > 0);
    }

    [Fact]
    public async Task Get_Weekly_ReturnsDataPoints()
    {
        var productId = await SeedProductAsync("MOV-W-001");
        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productId, 20, null, null, null));

        var response = await _client.GetAsync($"{BaseEndpoint}?period=Weekly");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content
            .ReadFromJsonAsync<GetInventoryMovementResponse>(JsonOptions);
        body!.Period.Should().Be("Weekly");
        body.DataPoints.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Get_Monthly_ReturnsDataPoints()
    {
        var productId = await SeedProductAsync("MOV-M-001");
        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productId, 15, null, null, null));
        await _client.PostAsJsonAsync(StockOutUrl, new StockOutRequest(productId, 5, null, null));

        var response = await _client.GetAsync($"{BaseEndpoint}?period=Monthly");
        var body     = await response.Content
            .ReadFromJsonAsync<GetInventoryMovementResponse>(JsonOptions);

        body!.DataPoints.Should().NotBeEmpty();

        var dp = body.DataPoints.First();
        dp.TotalStockIn.Should().Be(15);
        dp.TotalStockOut.Should().Be(5);
        dp.NetMovement.Should().Be(10);
        dp.TransactionCount.Should().Be(2);
    }

    [Fact]
    public async Task Get_WithDateRange_FiltersDataPoints()
    {
        var productId = await SeedProductAsync("MOV-RANGE-001");
        await _client.PostAsJsonAsync(StockInUrl, new StockInRequest(productId, 7, null, null, null));

        var from = DateTime.UtcNow.AddDays(-1).ToString("o");
        var to   = DateTime.UtcNow.AddDays(1).ToString("o");

        var response = await _client.GetAsync(
            $"{BaseEndpoint}?period=Daily&dateFrom={from}&dateTo={to}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content
            .ReadFromJsonAsync<GetInventoryMovementResponse>(JsonOptions);
        body!.DataPoints.Should().NotBeEmpty();
    }

    // ── 422 Validation ────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_InvalidPeriod_Returns422()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?period=Yearly");
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Get_EmptyPeriod_DefaultsToMonthlyAndReturns200()
    {
        // ASP.NET Core binds `?period=` to null for nullable string params;
        // the controller defaults null to "Monthly", so an empty period yields 200 OK.
        var response = await _client.GetAsync($"{BaseEndpoint}?period=");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Get_DateFromAfterDateTo_Returns422()
    {
        var from = DateTime.UtcNow.ToString("o");
        var to   = DateTime.UtcNow.AddDays(-1).ToString("o");

        var response = await _client.GetAsync(
            $"{BaseEndpoint}?period=Daily&dateFrom={from}&dateTo={to}");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
