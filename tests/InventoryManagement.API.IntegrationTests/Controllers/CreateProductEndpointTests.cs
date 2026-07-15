using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>POST /api/v1/products</c>.
///
/// The entire request pipeline runs as in production:
/// real MediatR → real pipeline behaviours (authorization, validation) →
/// real handler → EF Core InMemory database.
/// MediatR and controllers are NOT mocked.
///
/// Test database: EF Core InMemory (unique per factory instance).
/// Authentication: <see cref="TestCurrentUser"/> (authenticated, fixed UserId).
///
/// Naming convention: <c>Post_&lt;Scenario&gt;_Returns&lt;ExpectedStatus&gt;</c>
/// </summary>
public sealed class CreateProductEndpointTests
    : IClassFixture<RealPipelineWebApplicationFactory>
{
    private const string Endpoint = "/api/v1/products";

    private readonly HttpClient                      _client;
    private readonly RealPipelineWebApplicationFactory _factory;

    public CreateProductEndpointTests(RealPipelineWebApplicationFactory factory)
    {
        _factory = factory;
        _client  = factory.CreateClient();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns a fully valid <see cref="CreateProductRequest"/>.
    /// Use <c>with { … }</c> to override specific fields in individual tests.
    /// </summary>
    private static CreateProductRequest ValidRequest(Guid categoryId, string sku = "TST-VALID-001") =>
        new(
            Name:              "Widget Pro",
            Description:       "A great widget for testing",
            Sku:               sku,
            Barcode:           null,
            Price:             99.99m,
            CostPrice:         49.99m,
            InitialStock:      0,
            LowStockThreshold: 5,
            CategoryId:        categoryId,
            SupplierId:        null);

    /// <summary>Seeds a Category and returns its auto-generated Id.</summary>
    private async Task<Guid> SeedCategoryAsync(string name)
    {
        Guid id = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var category = new Category(
                name:        name,
                description: null,
                createdBy:   TestCurrentUser.FixedUserId,
                timestamp:   DateTime.UtcNow);

            db.Categories.Add(category);
            id = category.Id;
            return Task.CompletedTask;
        });
        return id;
    }

    /// <summary>
    /// Seeds an existing Product with the given SKU (and optional barcode) so
    /// subsequent requests with the same values trigger conflict responses.
    /// </summary>
    private async Task SeedProductAsync(
        Guid    categoryId,
        string  sku,
        string? barcode = null)
    {
        await _factory.SeedAsync(db =>
        {
            var product = new Product(
                name:              "Existing Product",
                description:       null,
                sku:               Sku.Of(sku),
                barcode:           barcode is null ? null : Barcode.Of(barcode),
                price:             Money.Of(100m),
                costPrice:         Money.Of(50m),
                initialStock:      0,
                lowStockThreshold: 5,
                categoryId:        categoryId,
                supplierId:        null,
                createdBy:         TestCurrentUser.FixedUserId,
                timestamp:         DateTime.UtcNow);

            db.Products.Add(product);
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// Asserts that the response body is RFC 7807 ProblemDetails
    /// (must contain a "type" property).
    /// </summary>
    private static async Task AssertProblemDetailsBodyAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.TryGetProperty("type", out _)
            .Should().BeTrue("response body must be RFC 7807 ProblemDetails with a 'type' field");
    }

    // ── Happy Path ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Post_ValidRequest_Returns201Created()
    {
        // Arrange
        var categoryId = await SeedCategoryAsync("Category-HappyPath");
        var request    = ValidRequest(categoryId, sku: "SKU-HAPPY-001");

        // Act
        var response = await _client.PostAsJsonAsync(Endpoint, request);

        // Assert — 201 Created + RFC 7807-compliant body with the new product id
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();

        var body = await response.Content.ReadFromJsonAsync<CreateProductResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().NotBe(Guid.Empty);
    }

    // ── Validation Failures → 422 Unprocessable Entity ───────────────────────

    [Fact]
    public async Task Post_EmptyName_Returns422UnprocessableEntity()
    {
        var categoryId = await SeedCategoryAsync("Category-EmptyName");
        var request    = ValidRequest(categoryId, sku: "SKU-EMPTYNAME-001") with { Name = "" };

        var response = await _client.PostAsJsonAsync(Endpoint, request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsBodyAsync(response);
    }

    [Fact]
    public async Task Post_EmptySku_Returns422UnprocessableEntity()
    {
        var categoryId = await SeedCategoryAsync("Category-EmptySku");
        var request    = ValidRequest(categoryId, sku: "SKU-IGNORED") with { Sku = "" };

        var response = await _client.PostAsJsonAsync(Endpoint, request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsBodyAsync(response);
    }

    [Fact]
    public async Task Post_EmptyCategoryId_Returns422UnprocessableEntity()
    {
        // Guid.Empty is explicitly rejected by the validator before the handler
        // even checks whether the category exists in the database.
        var request = ValidRequest(categoryId: Guid.Empty, sku: "SKU-EMPTYCAT-001");

        var response = await _client.PostAsJsonAsync(Endpoint, request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsBodyAsync(response);
    }

    [Fact]
    public async Task Post_EmptySupplierId_Returns422UnprocessableEntity()
    {
        // SupplierId = Guid.Empty is rejected by the validator ("must not be an
        // empty GUID when provided") to avoid a misleading 404 from the handler.
        var categoryId = await SeedCategoryAsync("Category-EmptySupplier");
        var request    = ValidRequest(categoryId, sku: "SKU-EMPTYSUP-001") with
        {
            SupplierId = Guid.Empty
        };

        var response = await _client.PostAsJsonAsync(Endpoint, request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsBodyAsync(response);
    }

    [Fact]
    public async Task Post_NegativeCostPrice_Returns422UnprocessableEntity()
    {
        var categoryId = await SeedCategoryAsync("Category-NegCost");
        var request    = ValidRequest(categoryId, sku: "SKU-NEGCOST-001") with { CostPrice = -1m };

        var response = await _client.PostAsJsonAsync(Endpoint, request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsBodyAsync(response);
    }

    [Fact]
    public async Task Post_SellingPriceLessThanCostPrice_Returns422UnprocessableEntity()
    {
        var categoryId = await SeedCategoryAsync("Category-PriceCross");
        var request    = ValidRequest(categoryId, sku: "SKU-PRICECROSS-001") with
        {
            Price     = 10m,
            CostPrice = 50m   // cost > selling price — cross-field rule violation
        };

        var response = await _client.PostAsJsonAsync(Endpoint, request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsBodyAsync(response);
    }

    [Fact]
    public async Task Post_NonZeroInitialStock_Returns422UnprocessableEntity()
    {
        // New products must start at zero stock; increases come through inventory
        // transactions, not via the create endpoint.
        var categoryId = await SeedCategoryAsync("Category-StockCheck");
        var request    = ValidRequest(categoryId, sku: "SKU-STOCK-001") with { InitialStock = 10 };

        var response = await _client.PostAsJsonAsync(Endpoint, request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsBodyAsync(response);
    }

    [Fact]
    public async Task Post_NegativeLowStockThreshold_Returns422UnprocessableEntity()
    {
        var categoryId = await SeedCategoryAsync("Category-ThresholdCheck");
        var request    = ValidRequest(categoryId, sku: "SKU-THRESH-001") with { LowStockThreshold = -1 };

        var response = await _client.PostAsJsonAsync(Endpoint, request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsBodyAsync(response);
    }

    // ── Business Validation → 404 Not Found ───────────────────────────────────

    [Fact]
    public async Task Post_CategoryNotFound_Returns404NotFound()
    {
        // The CategoryId is a valid non-empty GUID but is never seeded in the
        // InMemory database.  The handler returns Error.NotFound → 404.
        var request = ValidRequest(categoryId: Guid.NewGuid(), sku: "SKU-NOCAT-001");

        var response = await _client.PostAsJsonAsync(Endpoint, request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await AssertProblemDetailsBodyAsync(response);
    }

    [Fact]
    public async Task Post_SupplierNotFound_Returns404NotFound()
    {
        var categoryId = await SeedCategoryAsync("Category-NoSupplier");
        var request    = ValidRequest(categoryId, sku: "SKU-NOSUP-001") with
        {
            SupplierId = Guid.NewGuid()   // valid format, but not seeded in the database
        };

        var response = await _client.PostAsJsonAsync(Endpoint, request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await AssertProblemDetailsBodyAsync(response);
    }

    // ── Business Validation → 409 Conflict ───────────────────────────────────

    [Fact]
    public async Task Post_DuplicateSku_Returns409Conflict()
    {
        const string duplicateSku = "SKU-DUPE-SKU-001";
        var categoryId = await SeedCategoryAsync("Category-DupeSku");

        // Seed an existing product that already owns this SKU.
        await SeedProductAsync(categoryId, sku: duplicateSku);

        var request = ValidRequest(categoryId, sku: duplicateSku);

        var response = await _client.PostAsJsonAsync(Endpoint, request);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AssertProblemDetailsBodyAsync(response);
    }

    [Fact]
    public async Task Post_DuplicateBarcode_Returns409Conflict()
    {
        const string duplicateBarcode = "9781234567897";
        var categoryId = await SeedCategoryAsync("Category-DupeBarcode");

        // Existing product owns the barcode under a different SKU.
        await SeedProductAsync(categoryId, sku: "SKU-DUPE-BC-EXISTING-001", barcode: duplicateBarcode);

        var request = ValidRequest(categoryId, sku: "SKU-DUPE-BC-NEW-001") with
        {
            Barcode = duplicateBarcode
        };

        var response = await _client.PostAsJsonAsync(Endpoint, request);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AssertProblemDetailsBodyAsync(response);
    }
}
