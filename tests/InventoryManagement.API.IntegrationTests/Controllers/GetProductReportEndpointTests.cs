using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Reports.GetProductReport;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/reports/products</c>.
/// </summary>
public sealed class GetProductReportEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/reports/products";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetProductReportEndpointTests()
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
        List<T> Items, int TotalCount, int Page, int PageSize, int TotalPages,
        bool HasPreviousPage, bool HasNextPage);

    private async Task<(Guid ProductId, Guid CategoryId)> SeedProductAsync(
        string sku, string name, Guid? existingCategoryId = null, Guid? supplierId = null)
    {
        Guid productId  = Guid.Empty;
        Guid categoryId = existingCategoryId ?? Guid.Empty;

        await _factory.SeedAsync(db =>
        {
            Guid catId;
            if (existingCategoryId.HasValue)
            {
                catId = existingCategoryId.Value;
            }
            else
            {
                var cat = new Category($"PRR Cat {sku}", null, TestCurrentUser.FixedUserId, DateTime.UtcNow);
                db.Categories.Add(cat);
                catId = cat.Id;
                categoryId = catId;
            }

            var product = new Product(
                name: name, description: null,
                sku: Sku.Of(sku), barcode: null,
                price: Money.Of(20m), costPrice: null,
                initialStock: 10, lowStockThreshold: 2,
                categoryId: catId, supplierId: supplierId,
                createdBy: TestCurrentUser.FixedUserId, timestamp: DateTime.UtcNow);
            db.Products.Add(product);
            productId = product.Id;
            return Task.CompletedTask;
        });

        return (productId, categoryId);
    }

    // ── 200 OK ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_EmptyDatabase_Returns200WithEmptyPage()
    {
        var response = await _client.GetAsync(BaseEndpoint);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.Content
            .ReadFromJsonAsync<PagedResultDto<ProductReportResponse>>(JsonOptions);
        page!.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_WithProducts_ReturnsAllProducts()
    {
        await SeedProductAsync("PRR-001", "Alpha Widget");
        await SeedProductAsync("PRR-002", "Beta Widget");

        var response = await _client.GetAsync(BaseEndpoint);
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<ProductReportResponse>>(JsonOptions);

        page!.TotalCount.Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task Get_SearchByName_ReturnsMatchingProducts()
    {
        await SeedProductAsync("PRR-SRCH-001", "Unique Widget Alpha");
        await SeedProductAsync("PRR-SRCH-002", "Different Product Beta");

        var response = await _client.GetAsync($"{BaseEndpoint}?search=Unique+Widget");
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<ProductReportResponse>>(JsonOptions);

        page!.Items.Should().Contain(x => x.Sku == "PRR-SRCH-001");
        page.Items.Should().NotContain(x => x.Sku == "PRR-SRCH-002");
    }

    [Fact]
    public async Task Get_SearchBySku_ReturnsMatchingProducts()
    {
        await SeedProductAsync("PRR-SKUSRCH-001", "Any Product Name");

        var response = await _client.GetAsync($"{BaseEndpoint}?search=SKUSRCH");
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<ProductReportResponse>>(JsonOptions);

        page!.Items.Should().Contain(x => x.Sku == "PRR-SKUSRCH-001");
    }

    [Fact]
    public async Task Get_FilterByCategoryId_ReturnsOnlyThatCategory()
    {
        var (_, catId) = await SeedProductAsync("PRR-CAT-001", "Category Product");
        await SeedProductAsync("PRR-CAT-002", "Other Category Product");

        var response = await _client.GetAsync($"{BaseEndpoint}?categoryId={catId}");
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<ProductReportResponse>>(JsonOptions);

        page!.Items.Should().Contain(x => x.Sku == "PRR-CAT-001");
        page.Items.Should().NotContain(x => x.Sku == "PRR-CAT-002");
    }

    [Fact]
    public async Task Get_FilterByStatus_ReturnsOnlyMatchingStatus()
    {
        await SeedProductAsync("PRR-STAT-001", "Active Product Status");

        var response = await _client.GetAsync($"{BaseEndpoint}?status=Active");
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<ProductReportResponse>>(JsonOptions);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        page!.Items.Should().AllSatisfy(x => x.Status.Should().Be("Active"));
    }

    [Fact]
    public async Task Get_Pagination_Works()
    {
        for (var i = 1; i <= 5; i++)
            await SeedProductAsync($"PRR-PG-{i:D3}", $"Pagination Product {i:D3}");

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=2");
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<ProductReportResponse>>(JsonOptions);

        page!.PageSize.Should().Be(2);
        page.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task Get_ProductDetails_ContainCorrectFields()
    {
        await SeedProductAsync("PRR-DETAIL-001", "Detail Test Product");

        var response = await _client.GetAsync(BaseEndpoint);
        var page     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<ProductReportResponse>>(JsonOptions);

        var item = page!.Items.FirstOrDefault(x => x.Sku == "PRR-DETAIL-001");
        item.Should().NotBeNull();
        item!.Name.Should().Be("Detail Test Product");
        item.Price.Should().Be(20m);
        item.CurrentStock.Should().Be(10);
        item.LowStockThreshold.Should().Be(2);
        item.Status.Should().Be("Active");
    }

    // ── 422 Validation ────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_InvalidStatus_Returns422()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?status=UnknownStatus");
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Get_PageNumberZero_Returns422()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=0");
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Get_PageSizeExceedsMax_Returns422()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?pageSize=101");
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
