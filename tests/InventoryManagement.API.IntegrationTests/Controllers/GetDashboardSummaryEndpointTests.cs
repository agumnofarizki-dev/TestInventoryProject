using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Dashboard.GetSummary;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/dashboard/summary</c>.
/// </summary>
public sealed class GetDashboardSummaryEndpointTests : IAsyncLifetime
{
    private const string Endpoint = "/api/v1/dashboard/summary";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetDashboardSummaryEndpointTests()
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

    private async Task<Guid> SeedCategoryAsync(string name = "Test Category")
    {
        Guid id = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var category = new Category(name, null, TestCurrentUser.FixedUserId, DateTime.UtcNow);
            db.Categories.Add(category);
            id = category.Id;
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

    // ── Empty database ────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_EmptyDatabase_Returns200WithAllZeroes()
    {
        var response = await _client.GetAsync(Endpoint);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetSummaryResponse>(JsonOptions);
        body!.TotalProducts.Should().Be(0);
        body.TotalCategories.Should().Be(0);
        body.TotalSuppliers.Should().Be(0);
        body.CurrentInventoryQuantity.Should().Be(0);
        body.LowStockCount.Should().Be(0);
    }

    // ── With seeded data ──────────────────────────────────────────────────────

    [Fact]
    public async Task Get_WithProducts_ReturnsTotalProductsCount()
    {
        var catId = await SeedCategoryAsync("Summary Cat A");
        await SeedProductAsync("SUM-P01", stock: 10, threshold: 5, categoryId: catId);
        await SeedProductAsync("SUM-P02", stock: 20, threshold: 5, categoryId: catId);

        var response = await _client.GetAsync(Endpoint);
        var body     = await response.Content.ReadFromJsonAsync<GetSummaryResponse>(JsonOptions);

        body!.TotalProducts.Should().Be(2);
    }

    [Fact]
    public async Task Get_WithCategories_ReturnsTotalCategoriesCount()
    {
        await SeedCategoryAsync("Summary Cat 1");
        await SeedCategoryAsync("Summary Cat 2");
        await SeedCategoryAsync("Summary Cat 3");

        var response = await _client.GetAsync(Endpoint);
        var body     = await response.Content.ReadFromJsonAsync<GetSummaryResponse>(JsonOptions);

        body!.TotalCategories.Should().Be(3);
    }

    [Fact]
    public async Task Get_CurrentInventoryQuantity_SumsAllStock()
    {
        var catId = await SeedCategoryAsync("Summary Cat Stock");
        await SeedProductAsync("SUM-S01", stock: 15, threshold: 5, categoryId: catId);
        await SeedProductAsync("SUM-S02", stock: 25, threshold: 5, categoryId: catId);

        var response = await _client.GetAsync(Endpoint);
        var body     = await response.Content.ReadFromJsonAsync<GetSummaryResponse>(JsonOptions);

        body!.CurrentInventoryQuantity.Should().Be(40);
    }

    [Fact]
    public async Task Get_LowStockCount_OnlyCountsProductsAtOrBelowThreshold()
    {
        var catId = await SeedCategoryAsync("Summary Cat Low");
        await SeedProductAsync("SUM-L01", stock: 3,  threshold: 5, categoryId: catId); // low
        await SeedProductAsync("SUM-L02", stock: 5,  threshold: 5, categoryId: catId); // at threshold = low
        await SeedProductAsync("SUM-L03", stock: 10, threshold: 5, categoryId: catId); // ok

        var response = await _client.GetAsync(Endpoint);
        var body     = await response.Content.ReadFromJsonAsync<GetSummaryResponse>(JsonOptions);

        body!.LowStockCount.Should().Be(2);
    }
}
