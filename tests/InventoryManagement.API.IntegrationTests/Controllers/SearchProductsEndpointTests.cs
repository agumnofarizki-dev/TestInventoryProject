using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using InventoryManagement.Application.Features.Product.Search;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/products/search</c>.
///
/// <para>
/// Each test gets its own <see cref="RealPipelineWebApplicationFactory"/> instance
/// (and therefore its own isolated EF Core InMemory database) via
/// <see cref="IAsyncLifetime"/>.  xUnit creates a new class instance per test
/// method, so the constructor + <see cref="DisposeAsync"/> guarantee per-test
/// isolation with zero shared mutable state.
/// </para>
///
/// <para>
/// Naming convention: <c>Search_&lt;Scenario&gt;_Returns&lt;ExpectedStatus&gt;</c>
/// </para>
/// </summary>
public sealed class SearchProductsEndpointTests : IAsyncLifetime
{
    private const string Endpoint = "/api/v1/products/search";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public SearchProductsEndpointTests()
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

    // ── JSON helpers ──────────────────────────────────────────────────────────

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Local mirror of <c>PagedResult&lt;T&gt;</c> for JSON deserialisation.
    /// The production type has a private constructor; STJ cannot use it.
    /// </summary>
    private sealed record PagedResultDto<T>(
        List<T> Items,
        int     TotalCount,
        int     Page,
        int     PageSize,
        int     TotalPages,
        bool    HasPreviousPage,
        bool    HasNextPage
    );

    private async Task<PagedResultDto<SearchProductsResponse>> ReadPagedResultAsync(
        HttpResponseMessage response)
        => (await response.Content
               .ReadFromJsonAsync<PagedResultDto<SearchProductsResponse>>(JsonOptions))!;

    // ── Seed helpers ──────────────────────────────────────────────────────────

    private async Task<Guid> SeedCategoryAsync()
    {
        Guid id = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var cat = new Category(
                name:        "Search Test Category",
                description: null,
                createdBy:   TestCurrentUser.FixedUserId,
                timestamp:   DateTime.UtcNow);
            db.Categories.Add(cat);
            id = cat.Id;
            return Task.CompletedTask;
        });
        return id;
    }

    /// <summary>
    /// Seeds a catalogue designed so each test can target a specific match field:
    ///
    /// <list type="table">
    ///   <listheader><term>Name</term><term>SKU</term><term>Barcode</term></listheader>
    ///   <item><term>Laptop Pro</term>     <term>LAP-0001</term><term>—</term></item>
    ///   <item><term>Desktop PC</term>     <term>DSK-0001</term><term>EAN-DESKTOP-123</term></item>
    ///   <item><term>Mouse Wireless</term> <term>MSE-0001</term><term>—</term></item>
    ///   <item><term>USB Hub</term>        <term>USB-0001</term><term>EAN-USB-456</term></item>
    /// </list>
    ///
    /// The shared SKU suffix "-0001" intentionally appears in all SKUs so that a
    /// search for "0001" tests the multi-row, multi-field OR path.
    /// </summary>
    private async Task SeedCatalogueAsync(Guid categoryId)
    {
        await _factory.SeedAsync(db =>
        {
            db.Products.AddRange(
                new Product(
                    name:              "Laptop Pro",
                    description:       null,
                    sku:               Sku.Of("LAP-0001"),
                    barcode:           null,
                    price:             Money.Of(999m),
                    costPrice:         Money.Of(600m),
                    initialStock:      0,
                    lowStockThreshold: 5,
                    categoryId:        categoryId,
                    supplierId:        null,
                    createdBy:         TestCurrentUser.FixedUserId,
                    timestamp:         DateTime.UtcNow),

                new Product(
                    name:              "Desktop PC",
                    description:       null,
                    sku:               Sku.Of("DSK-0001"),
                    barcode:           Barcode.Of("EAN-DESKTOP-123"),
                    price:             Money.Of(1299m),
                    costPrice:         Money.Of(800m),
                    initialStock:      0,
                    lowStockThreshold: 5,
                    categoryId:        categoryId,
                    supplierId:        null,
                    createdBy:         TestCurrentUser.FixedUserId,
                    timestamp:         DateTime.UtcNow),

                new Product(
                    name:              "Mouse Wireless",
                    description:       null,
                    sku:               Sku.Of("MSE-0001"),
                    barcode:           null,
                    price:             Money.Of(49m),
                    costPrice:         Money.Of(20m),
                    initialStock:      0,
                    lowStockThreshold: 5,
                    categoryId:        categoryId,
                    supplierId:        null,
                    createdBy:         TestCurrentUser.FixedUserId,
                    timestamp:         DateTime.UtcNow),

                new Product(
                    name:              "USB Hub",
                    description:       null,
                    sku:               Sku.Of("USB-0001"),
                    barcode:           Barcode.Of("EAN-USB-456"),
                    price:             Money.Of(29m),
                    costPrice:         Money.Of(10m),
                    initialStock:      0,
                    lowStockThreshold: 5,
                    categoryId:        categoryId,
                    supplierId:        null,
                    createdBy:         TestCurrentUser.FixedUserId,
                    timestamp:         DateTime.UtcNow));

            return Task.CompletedTask;
        });
    }

    // ── Validation tests ──────────────────────────────────────────────────────

    [Fact]
    public async Task Search_EmptyKeyword_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync($"{Endpoint}?keyword=&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Search_WhitespaceKeyword_Returns422UnprocessableEntity()
    {
        // URL-encoded space — the validator receives an empty string after trim
        // in the ValidationBehavior (FluentValidation's NotEmpty treats whitespace as empty).
        var response = await _client.GetAsync($"{Endpoint}?keyword=%20&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Search_KeywordExceedsMaxLength_Returns422UnprocessableEntity()
    {
        var tooLong  = new string('a', SearchProductsValidator.MaxKeywordLength + 1);
        var response = await _client.GetAsync($"{Endpoint}?keyword={tooLong}&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Search_ZeroPageNumber_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync($"{Endpoint}?keyword=laptop&pageNumber=0&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Search_ZeroPageSize_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync($"{Endpoint}?keyword=laptop&pageNumber=1&pageSize=0");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Search_PageSizeExceedsMax_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync(
            $"{Endpoint}?keyword=laptop&pageNumber=1&pageSize={SearchProductsValidator.MaxPageSize + 1}");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    // ── Happy-path: field-level matching ─────────────────────────────────────

    [Fact]
    public async Task Search_KeywordMatchesName_Returns200WithMatchingProduct()
    {
        var categoryId = await SeedCategoryAsync();
        await SeedCatalogueAsync(categoryId);

        // "laptop" appears only in "Laptop Pro" name
        var response = await _client.GetAsync($"{Endpoint}?keyword=laptop&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ReadPagedResultAsync(response);
        body.TotalCount.Should().Be(1);
        body.Items.Should().HaveCount(1);
        body.Items[0].Name.Should().Be("Laptop Pro");
        body.Items[0].Sku.Should().Be("LAP-0001");
    }

    [Fact]
    public async Task Search_KeywordMatchesSku_Returns200WithMatchingProduct()
    {
        var categoryId = await SeedCategoryAsync();
        await SeedCatalogueAsync(categoryId);

        // "DSK" appears only in SKU "DSK-0001" (Desktop PC)
        var response = await _client.GetAsync($"{Endpoint}?keyword=DSK&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ReadPagedResultAsync(response);
        body.TotalCount.Should().Be(1);
        body.Items.Should().HaveCount(1);
        body.Items[0].Name.Should().Be("Desktop PC");
        body.Items[0].Sku.Should().Be("DSK-0001");
    }

    [Fact]
    public async Task Search_KeywordMatchesBarcode_Returns200WithMatchingProduct()
    {
        var categoryId = await SeedCategoryAsync();
        await SeedCatalogueAsync(categoryId);

        // "EAN-DESKTOP" appears only in Desktop PC barcode
        var response = await _client.GetAsync($"{Endpoint}?keyword=EAN-DESKTOP&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ReadPagedResultAsync(response);
        body.TotalCount.Should().Be(1);
        body.Items.Should().HaveCount(1);
        body.Items[0].Name.Should().Be("Desktop PC");
        body.Items[0].Barcode.Should().Be("EAN-DESKTOP-123");
    }

    [Fact]
    public async Task Search_IsCaseInsensitive_Returns200WithMatchingProduct()
    {
        var categoryId = await SeedCategoryAsync();
        await SeedCatalogueAsync(categoryId);

        // Uppercase "LAPTOP" should still find "Laptop Pro"
        var response = await _client.GetAsync($"{Endpoint}?keyword=LAPTOP&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ReadPagedResultAsync(response);
        body.TotalCount.Should().Be(1);
        body.Items[0].Name.Should().Be("Laptop Pro");
    }

    [Fact]
    public async Task Search_KeywordMatchesAcrossMultipleProducts_Returns200WithAllMatches()
    {
        var categoryId = await SeedCategoryAsync();
        await SeedCatalogueAsync(categoryId);

        // "0001" is the shared SKU suffix — matches all 4 products via SKU
        var response = await _client.GetAsync($"{Endpoint}?keyword=0001&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ReadPagedResultAsync(response);
        body.TotalCount.Should().Be(4);
        body.Items.Should().HaveCount(4);
    }

    [Fact]
    public async Task Search_KeywordMatchesProductsWithAndWithoutBarcode_ReturnsBothTypes()
    {
        var categoryId = await SeedCategoryAsync();
        await SeedCatalogueAsync(categoryId);

        // "EAN" appears in both barcodes: EAN-DESKTOP-123 and EAN-USB-456
        var response = await _client.GetAsync($"{Endpoint}?keyword=EAN&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ReadPagedResultAsync(response);
        body.TotalCount.Should().Be(2);
        body.Items.Select(i => i.Name).Should().BeEquivalentTo(["Desktop PC", "USB Hub"]);
    }

    [Fact]
    public async Task Search_NoMatchingProducts_Returns200WithEmptyPage()
    {
        var categoryId = await SeedCategoryAsync();
        await SeedCatalogueAsync(categoryId);

        var response = await _client.GetAsync($"{Endpoint}?keyword=zzznotfound&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ReadPagedResultAsync(response);
        body.TotalCount.Should().Be(0);
        body.TotalPages.Should().Be(0);
        body.HasNextPage.Should().BeFalse();
        body.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Search_EmptyDatabase_Returns200WithEmptyPage()
    {
        // No seeding — database is empty
        var response = await _client.GetAsync($"{Endpoint}?keyword=laptop&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ReadPagedResultAsync(response);
        body.TotalCount.Should().Be(0);
        body.Items.Should().BeEmpty();
    }

    // ── Happy-path: pagination ────────────────────────────────────────────────

    [Fact]
    public async Task Search_FirstPage_Returns200WithCorrectSubsetSortedByName()
    {
        var categoryId = await SeedCategoryAsync();
        await SeedCatalogueAsync(categoryId);

        // "0001" matches all 4 products; pageSize=2 → 2 pages
        var response = await _client.GetAsync($"{Endpoint}?keyword=0001&pageNumber=1&pageSize=2");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ReadPagedResultAsync(response);
        body.TotalCount.Should().Be(4);
        body.Page.Should().Be(1);
        body.PageSize.Should().Be(2);
        body.TotalPages.Should().Be(2);
        body.HasPreviousPage.Should().BeFalse();
        body.HasNextPage.Should().BeTrue();
        body.Items.Should().HaveCount(2);

        // Handler orders by Name ASC — first two alphabetically are:
        // "Desktop PC" < "Laptop Pro" < "Mouse Wireless" < "USB Hub"
        body.Items[0].Name.Should().Be("Desktop PC");
        body.Items[1].Name.Should().Be("Laptop Pro");
    }

    [Fact]
    public async Task Search_SecondPage_Returns200WithRemainingItems()
    {
        var categoryId = await SeedCategoryAsync();
        await SeedCatalogueAsync(categoryId);

        var response = await _client.GetAsync($"{Endpoint}?keyword=0001&pageNumber=2&pageSize=2");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ReadPagedResultAsync(response);
        body.TotalCount.Should().Be(4);
        body.Page.Should().Be(2);
        body.TotalPages.Should().Be(2);
        body.HasPreviousPage.Should().BeTrue();
        body.HasNextPage.Should().BeFalse();
        body.Items.Should().HaveCount(2);
        body.Items[0].Name.Should().Be("Mouse Wireless");
        body.Items[1].Name.Should().Be("USB Hub");
    }

    [Fact]
    public async Task Search_PageBeyondLastPage_Returns200WithEmptyItems()
    {
        var categoryId = await SeedCategoryAsync();
        await SeedCatalogueAsync(categoryId);

        // "0001" matches 4 products, pageSize=2 → 2 pages; page 5 is beyond the end
        var response = await _client.GetAsync($"{Endpoint}?keyword=0001&pageNumber=5&pageSize=2");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ReadPagedResultAsync(response);
        body.TotalCount.Should().Be(4);
        body.Page.Should().Be(5);
        body.TotalPages.Should().Be(2);
        body.HasNextPage.Should().BeFalse();
        body.Items.Should().BeEmpty();
    }

    // ── Response shape ────────────────────────────────────────────────────────

    [Fact]
    public async Task Search_ResponseShape_ContainsExpectedFields()
    {
        var categoryId = await SeedCategoryAsync();
        await SeedCatalogueAsync(categoryId);

        var response = await _client.GetAsync($"{Endpoint}?keyword=Desktop&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ReadPagedResultAsync(response);
        body.Items.Should().HaveCount(1);

        var item = body.Items[0];
        item.Id.Should().NotBeEmpty();
        item.Name.Should().Be("Desktop PC");
        item.Sku.Should().Be("DSK-0001");
        item.Barcode.Should().Be("EAN-DESKTOP-123");
        item.Price.Should().Be(1299m);
        item.CurrentStock.Should().Be(0);
        item.IsLowStock.Should().BeTrue();   // 0 <= 5
        item.Status.Should().Be("Active");
        item.CategoryId.Should().Be(categoryId);
    }

    [Fact]
    public async Task Search_ProductWithoutBarcode_ReturnsBarcodeAsNull()
    {
        var categoryId = await SeedCategoryAsync();
        await SeedCatalogueAsync(categoryId);

        var response = await _client.GetAsync($"{Endpoint}?keyword=laptop&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ReadPagedResultAsync(response);
        body.Items.Should().HaveCount(1);
        body.Items[0].Barcode.Should().BeNull();
    }
}
