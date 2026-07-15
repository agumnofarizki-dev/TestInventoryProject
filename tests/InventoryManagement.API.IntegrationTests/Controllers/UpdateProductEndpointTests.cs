using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using InventoryManagement.Application.Features.Product.Update;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.AspNetCore.Http;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>PUT /api/v1/products/{id}</c>.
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
/// <strong>Naming convention:</strong> <c>Put_&lt;Scenario&gt;_Returns&lt;ExpectedStatus&gt;</c>
/// </para>
///
/// <para>
/// <strong>Pipeline under test (real, no mocks):</strong>
/// HTTP → routing → model binding → <c>[ApiController]</c> model state →
/// MediatR → <c>AuthorizationBehavior</c> → <c>ValidationBehavior</c> →
/// <c>UpdateProductHandler</c> → EF Core InMemory.
/// </para>
/// </summary>
public sealed class UpdateProductEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/products";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public UpdateProductEndpointTests()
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

    private static string EndpointFor(Guid id) => $"{BaseEndpoint}/{id}";

    private static async Task AssertProblemDetailsAsync(
        HttpResponseMessage response, int expectedStatus)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);

        doc.RootElement.TryGetProperty("type",   out _)
           .Should().BeTrue("RFC 7807 ProblemDetails must contain a 'type' field");
        doc.RootElement.TryGetProperty("title",  out _)
           .Should().BeTrue("RFC 7807 ProblemDetails must contain a 'title' field");
        doc.RootElement.TryGetProperty("status", out var statusProp)
           .Should().BeTrue("RFC 7807 ProblemDetails must contain a 'status' field");

        statusProp.GetInt32().Should().Be(expectedStatus);
    }

    // ── Seed helpers ──────────────────────────────────────────────────────────

    /// <summary>Seeds a Category and returns its id.</summary>
    private async Task<Guid> SeedCategoryAsync(string name = "Update Test Category")
    {
        Guid id = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var cat = new Category(
                name:        name,
                description: null,
                createdBy:   TestCurrentUser.FixedUserId,
                timestamp:   DateTime.UtcNow);
            db.Categories.Add(cat);
            id = cat.Id;
            return Task.CompletedTask;
        });
        return id;
    }

    /// <summary>Seeds a Supplier and returns its id.</summary>
    private async Task<Guid> SeedSupplierAsync(string name = "Update Test Supplier")
    {
        Guid id = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var supplier = new Supplier(
                name:          name,
                email:         Email.Of("supplier@test.com"),
                phone:         null,
                address:       null,
                contactPerson: null,
                notes:         null,
                createdBy:     TestCurrentUser.FixedUserId,
                timestamp:     DateTime.UtcNow);
            db.Suppliers.Add(supplier);
            id = supplier.Id;
            return Task.CompletedTask;
        });
        return id;
    }

    /// <summary>
    /// Seeds a Product and returns its id and the original SKU value so tests
    /// can submit it back unchanged.
    /// </summary>
    private async Task<(Guid ProductId, string Sku)> SeedProductAsync(
        Guid    categoryId,
        string  sku,
        string? barcode     = null,
        Guid?   supplierId  = null)
    {
        Guid productId = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var product = new Product(
                name:              "Seeded Product",
                description:       null,
                sku:               Sku.Of(sku),
                barcode:           barcode is null ? null : Barcode.Of(barcode),
                price:             Money.Of(100m),
                costPrice:         Money.Of(50m),
                initialStock:      10,
                lowStockThreshold: 5,
                categoryId:        categoryId,
                supplierId:        supplierId,
                createdBy:         TestCurrentUser.FixedUserId,
                timestamp:         DateTime.UtcNow);
            db.Products.Add(product);
            productId = product.Id;
            return Task.CompletedTask;
        });

        // Sku.Of() uppercases on creation — return the normalised value so tests
        // submit the exact stored SKU and avoid false-positive conflict responses.
        return (productId, sku.ToUpperInvariant());
    }

    /// <summary>
    /// Returns a fully valid <see cref="UpdateProductRequest"/> for the given category.
    /// Use <c>with { … }</c> to override individual fields per test.
    /// </summary>
    private static UpdateProductRequest ValidRequest(Guid categoryId, string sku) =>
        new(
            Name:          "Updated Widget Pro",
            Description:   "An updated description",
            Sku:           sku,
            Barcode:       null,
            SellingPrice:  149.99m,
            PurchasePrice: 75m,
            MinimumStock:  3,
            CategoryId:    categoryId,
            SupplierId:    null,
            Status:        "Active");

    // ── Happy path ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Put_ValidRequest_Returns200Ok()
    {
        // Arrange
        var categoryId          = await SeedCategoryAsync("Cat-Success");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-HAPPY-001");
        var request             = ValidRequest(categoryId, origSku);

        // Act
        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        // Assert — status
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        // Assert — response body
        var body = await response.Content.ReadFromJsonAsync<UpdateProductResponse>(JsonOptions);
        body.Should().NotBeNull();
        body!.Id.Should().Be(productId);
        body.Message.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Put_ValidRequest_DatabaseReflectsChanges()
    {
        // Arrange
        var categoryIdA          = await SeedCategoryAsync("Cat-DbVerify-A");
        var categoryIdB          = await SeedCategoryAsync("Cat-DbVerify-B");
        var supplierId           = await SeedSupplierAsync("Supplier-DbVerify");
        var (productId, origSku) = await SeedProductAsync(categoryIdA, "UPD-DBCHK-001");

        var request = new UpdateProductRequest(
            Name:          "New Product Name",
            Description:   "New description",
            Sku:           origSku,
            Barcode:       "BARCODE-NEW-001",
            SellingPrice:  299m,
            PurchasePrice: 150m,
            MinimumStock:  10,
            CategoryId:    categoryIdB,
            SupplierId:    supplierId,
            Status:        "Inactive");

        // Act
        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        // Assert — read back from the InMemory database directly
        await _factory.SeedAsync(async db =>
        {
            var saved = await db.Products.FindAsync(productId);
            saved.Should().NotBeNull();
            saved!.Name.Should().Be("New Product Name");
            saved.Description.Should().Be("New description");
            saved.Barcode!.Value.Should().Be("BARCODE-NEW-001");
            saved.Price.Amount.Should().Be(299m);
            saved.CostPrice!.Amount.Should().Be(150m);
            saved.LowStockThreshold.Should().Be(10);
            saved.CategoryId.Should().Be(categoryIdB);
            saved.SupplierId.Should().Be(supplierId);
            saved.Status.ToString().Should().Be("Inactive");
            saved.UpdatedBy.Should().Be(TestCurrentUser.FixedUserId);
        });
    }

    [Fact]
    public async Task Put_ValidRequest_WithSupplier_Returns200Ok()
    {
        // Arrange
        var categoryId           = await SeedCategoryAsync("Cat-WithSupplier");
        var supplierId           = await SeedSupplierAsync("Supplier-WithSupplier");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-SUP-001");
        var request              = ValidRequest(categoryId, origSku) with { SupplierId = supplierId };

        // Act
        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Put_ClearBarcode_Returns200Ok()
    {
        // Arrange — product starts with a barcode; update omits it (null)
        var categoryId           = await SeedCategoryAsync("Cat-ClearBarcode");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-CLR-001", barcode: "BARCODE-TO-CLEAR");
        var request              = ValidRequest(categoryId, origSku) with { Barcode = null };

        // Act
        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        // Assert — null barcode is a valid update (clearing an existing barcode)
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Put_StatusChange_Returns200Ok()
    {
        // Arrange — verify each valid status transition is accepted
        var categoryId           = await SeedCategoryAsync("Cat-Status");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-STATUS-001");
        var request              = ValidRequest(categoryId, origSku) with { Status = "Discontinued" };

        // Act
        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ── 404 Not Found — product does not exist ────────────────────────────────

    [Fact]
    public async Task Put_ProductNotFound_Returns404NotFound()
    {
        // Arrange — use a real category so the handler reaches the product check
        var categoryId  = await SeedCategoryAsync("Cat-NotFound");
        var nonExistent = Guid.NewGuid();
        var request     = ValidRequest(categoryId, "UPD-NOTFND-001");

        // Act
        var response = await _client.PutAsJsonAsync(EndpointFor(nonExistent), request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await AssertProblemDetailsAsync(response, StatusCodes.Status404NotFound);
    }

    // ── 409 Conflict — SKU immutability ──────────────────────────────────────

    [Fact]
    public async Task Put_SkuMismatch_Returns409Conflict()
    {
        // Arrange — submit a SKU that is different from the stored one
        var categoryId           = await SeedCategoryAsync("Cat-SkuMismatch");
        var (productId, _)       = await SeedProductAsync(categoryId, "UPD-ORIG-SKU-001");
        var request              = ValidRequest(categoryId, "UPD-DIFFERENT-SKU");

        // Act
        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AssertProblemDetailsAsync(response, StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task Put_SkuMismatch_ProblemDetails_ContainsSkuImmutableCode()
    {
        // Arrange
        var categoryId     = await SeedCategoryAsync("Cat-SkuCode");
        var (productId, _) = await SeedProductAsync(categoryId, "UPD-ORIG-002");
        var request        = ValidRequest(categoryId, "UPD-DIFF-002");

        // Act
        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        // Assert — the 'title' field exposes the domain error code
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString()
           .Should().Be("Product.SkuImmutable");
    }

    // ── 409 Conflict — duplicate barcode ─────────────────────────────────────

    [Fact]
    public async Task Put_DuplicateBarcode_Returns409Conflict()
    {
        // Arrange — seed a second product that already owns the barcode we want to assign
        var categoryId             = await SeedCategoryAsync("Cat-DupBarcode");
        var (productId, origSku)   = await SeedProductAsync(categoryId, "UPD-NOBC-001");
        await SeedProductAsync(categoryId, "UPD-HASBC-001", barcode: "EAN-TAKEN-001");

        var request = ValidRequest(categoryId, origSku) with { Barcode = "EAN-TAKEN-001" };

        // Act
        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AssertProblemDetailsAsync(response, StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task Put_SameBarcodeAsOwn_Returns200Ok()
    {
        // Arrange — updating a product with its own existing barcode is not a conflict
        var categoryId           = await SeedCategoryAsync("Cat-SameBarcode");
        var (productId, origSku) = await SeedProductAsync(
            categoryId, "UPD-OWNBC-001", barcode: "EAN-OWN-001");
        var request = ValidRequest(categoryId, origSku) with { Barcode = "EAN-OWN-001" };

        // Act
        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        // Assert — keeping the same barcode must not be treated as a conflict
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ── 404 Not Found — category does not exist ───────────────────────────────

    [Fact]
    public async Task Put_CategoryNotFound_Returns404NotFound()
    {
        // Arrange — seed the product under a valid category, then update with a non-existent one
        var realCategory         = await SeedCategoryAsync("Cat-Real");
        var (productId, origSku) = await SeedProductAsync(realCategory, "UPD-BADCAT-001");
        var request              = ValidRequest(Guid.NewGuid(), origSku);

        // Act
        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await AssertProblemDetailsAsync(response, StatusCodes.Status404NotFound);
    }

    // ── 404 Not Found — supplier does not exist ───────────────────────────────

    [Fact]
    public async Task Put_SupplierNotFound_Returns404NotFound()
    {
        // Arrange — provide a SupplierId that was never seeded
        var categoryId           = await SeedCategoryAsync("Cat-BadSupplier");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-BADSUP-001");
        var request              = ValidRequest(categoryId, origSku) with { SupplierId = Guid.NewGuid() };

        // Act
        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await AssertProblemDetailsAsync(response, StatusCodes.Status404NotFound);
    }

    // ── 422 Unprocessable Entity — FluentValidation failures ─────────────────

    [Fact]
    public async Task Put_EmptyName_Returns422UnprocessableEntity()
    {
        var categoryId           = await SeedCategoryAsync("Cat-EmptyName");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-MNAME-001");
        var request              = ValidRequest(categoryId, origSku) with { Name = "" };

        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task Put_NameExceedsMaxLength_Returns422UnprocessableEntity()
    {
        var categoryId           = await SeedCategoryAsync("Cat-LongName");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-LNAME-001");
        var request              = ValidRequest(categoryId, origSku) with { Name = new string('X', 201) };

        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task Put_EmptySku_Returns422UnprocessableEntity()
    {
        var categoryId           = await SeedCategoryAsync("Cat-EmptySku");
        var (productId, _)       = await SeedProductAsync(categoryId, "UPD-MSKU-001");
        var request              = ValidRequest(categoryId, sku: "") ;

        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task Put_InvalidSkuCharacters_Returns422UnprocessableEntity()
    {
        var categoryId           = await SeedCategoryAsync("Cat-BadSku");
        var (productId, _)       = await SeedProductAsync(categoryId, "UPD-BADSKU-001");
        var request              = ValidRequest(categoryId, "INVALID SKU!"); // space and ! are forbidden

        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task Put_NegativeSellingPrice_Returns422UnprocessableEntity()
    {
        var categoryId           = await SeedCategoryAsync("Cat-NegSell");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-NSELL-001");
        var request              = ValidRequest(categoryId, origSku) with { SellingPrice = -0.01m };

        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task Put_NegativePurchasePrice_Returns422UnprocessableEntity()
    {
        var categoryId           = await SeedCategoryAsync("Cat-NegCost");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-NCOST-001");
        var request              = ValidRequest(categoryId, origSku) with { PurchasePrice = -1m };

        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task Put_SellingPriceLessThanPurchasePrice_Returns422UnprocessableEntity()
    {
        var categoryId           = await SeedCategoryAsync("Cat-PriceOrder");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-PORD-001");
        var request              = ValidRequest(categoryId, origSku) with
        {
            SellingPrice  = 50m,
            PurchasePrice = 100m  // purchase > selling — violates cross-field rule
        };

        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task Put_NegativeMinimumStock_Returns422UnprocessableEntity()
    {
        var categoryId           = await SeedCategoryAsync("Cat-NegStock");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-NSTK-001");
        var request              = ValidRequest(categoryId, origSku) with { MinimumStock = -1 };

        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task Put_EmptyCategoryId_Returns422UnprocessableEntity()
    {
        // Guid.Empty is rejected by the validator before the handler queries the DB
        var categoryId           = await SeedCategoryAsync("Cat-EmptyCatId");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-ECAT-001");
        var request              = ValidRequest(Guid.Empty, origSku);

        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task Put_InvalidStatus_Returns422UnprocessableEntity()
    {
        var categoryId           = await SeedCategoryAsync("Cat-BadStatus");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-BSTAT-001");
        var request              = ValidRequest(categoryId, origSku) with { Status = "Archived" };

        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task Put_EmptyStatus_Returns422UnprocessableEntity()
    {
        var categoryId           = await SeedCategoryAsync("Cat-EmptyStatus");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-ESTAT-001");
        var request              = ValidRequest(categoryId, origSku) with { Status = "" };

        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task Put_EmptyStringBarcode_Returns422UnprocessableEntity()
    {
        // An explicitly empty string barcode is rejected by the validator;
        // only null (clear) or a non-empty string (set) are valid.
        var categoryId           = await SeedCategoryAsync("Cat-EmptyBarcode");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-EBRC-001");
        var request              = ValidRequest(categoryId, origSku) with { Barcode = "" };

        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task Put_EmptyStringDescription_Returns422UnprocessableEntity()
    {
        // An explicitly empty string description is rejected by the validator;
        // only null (clear) or a non-empty string (set) are valid.
        var categoryId           = await SeedCategoryAsync("Cat-EmptyDesc");
        var (productId, origSku) = await SeedProductAsync(categoryId, "UPD-EDESC-001");
        var request              = ValidRequest(categoryId, origSku) with { Description = "" };

        var response = await _client.PutAsJsonAsync(EndpointFor(productId), request);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await AssertProblemDetailsAsync(response, StatusCodes.Status422UnprocessableEntity);
    }
}
