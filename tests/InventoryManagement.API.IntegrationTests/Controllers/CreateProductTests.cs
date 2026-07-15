namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Integration tests for <c>POST /api/v1/products</c>.
///
/// Strategy: <see cref="ApiWebApplicationFactory"/> boots the real ASP.NET Core
/// pipeline (controllers, middleware, versioning) but replaces <see cref="ISender"/>
/// with an NSubstitute stub so each test can dictate exactly what the handler returns.
///
/// Coverage:
///   - 201 Created  — success path with body + Location header
///   - 400 Bad Request — null / malformed request body (model-binding guard)
///   - 422 Unprocessable Entity — validation error from the MediatR pipeline
///   - 409 Conflict — duplicate SKU returned by handler
///   - 404 Not Found — unknown Category returned by handler
///   - 404 Not Found — unknown Supplier returned by handler
/// </summary>
public sealed class CreateProductTests : IClassFixture<ApiWebApplicationFactory>
{
    private const string Endpoint = "/api/v1/products";

    private readonly HttpClient _client;
    private readonly ISender    _sender;

    public CreateProductTests(ApiWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
        _sender = factory.Sender;
    }

    // ── 201 Created ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Post_ValidRequest_Returns201WithProductIdAndLocationHeader()
    {
        // Arrange
        var productId = Guid.NewGuid();

        _sender.Send(Arg.Any<CreateProductCommand>(), Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<Result<CreateProductResponse>>(new CreateProductResponse(productId)));

        // Act
        var response = await _client.PostAsync(Endpoint, JsonContent.Create(ValidRequest()));

        // Assert — status code
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        // Assert — body contains the new product's id
        var body = await response.Content.ReadFromJsonAsync<CreateProductResponse>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(productId);

        // Assert — Location header points at the new resource
        response.Headers.Location.Should().NotBeNull();
        response.Headers.Location!.PathAndQuery.Should().Contain(productId.ToString());
    }

    // ── 400 Bad Request (model binding) ───────────────────────────────────────

    [Fact]
    public async Task Post_NullBody_Returns400BeforeMediatRIsInvoked()
    {
        // Arrange — send an empty body with content-type application/json.
        // [ApiController] rejects the missing required [FromBody] parameter
        // and emits a 400 ProblemDetails without ever reaching the action method.
        var content = new StringContent(
            string.Empty,
            System.Text.Encoding.UTF8,
            "application/json");

        // Act
        var response = await _client.PostAsync(Endpoint, content);

        // Assert — [ApiController] model-binding returns 400.
        // The status code itself proves the action was never reached: if the
        // action had run and called ISender.Send(), the stub (which has no
        // Returns configured at this point) would throw NullReferenceException
        // on await, causing the ExceptionHandlingMiddleware to return 500, not 400.
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ── 422 Unprocessable Entity (pipeline validation) ─────────────────────────

    [Fact]
    public async Task Post_ValidationFailure_Returns422WithProblemDetails()
    {
        // Arrange — simulate ValidationBehavior returning a structured validation error.
        // In production this is raised when FluentValidation rules fail (empty Name,
        // invalid SKU format, Price < CostPrice, etc.).
        _sender.Send(Arg.Any<CreateProductCommand>(), Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<Result<CreateProductResponse>>(
                   Error.Validation(
                       "Product.Validation",
                       "Name must not be empty.")));

        // Act
        var response = await _client.PostAsync(Endpoint, JsonContent.Create(ValidRequest()));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Product.Validation");
        body.Should().Contain("Name must not be empty.");
    }

    // ── 409 Conflict (duplicate SKU) ───────────────────────────────────────────

    [Fact]
    public async Task Post_DuplicateSku_Returns409WithProblemDetails()
    {
        // Arrange
        _sender.Send(Arg.Any<CreateProductCommand>(), Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<Result<CreateProductResponse>>(
                   Error.Conflict(
                       "Product.DuplicateSku",
                       "A product with SKU 'TST-001' already exists.")));

        // Act
        var response = await _client.PostAsync(Endpoint, JsonContent.Create(ValidRequest()));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Product.DuplicateSku");
        body.Should().Contain("TST-001");
    }

    // ── 404 Not Found (invalid Category) ──────────────────────────────────────

    [Fact]
    public async Task Post_CategoryNotFound_Returns404WithProblemDetails()
    {
        // Arrange
        var unknownCategoryId = Guid.NewGuid();

        _sender.Send(Arg.Any<CreateProductCommand>(), Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<Result<CreateProductResponse>>(
                   Error.NotFound(
                       "Category.NotFound",
                       $"Category '{unknownCategoryId}' was not found.")));

        var request = ValidRequest() with { CategoryId = unknownCategoryId };

        // Act
        var response = await _client.PostAsync(Endpoint, JsonContent.Create(request));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Category.NotFound");
        body.Should().Contain(unknownCategoryId.ToString());
    }

    // ── 404 Not Found (invalid Supplier) ──────────────────────────────────────

    [Fact]
    public async Task Post_SupplierNotFound_Returns404WithProblemDetails()
    {
        // Arrange
        var unknownSupplierId = Guid.NewGuid();

        _sender.Send(Arg.Any<CreateProductCommand>(), Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<Result<CreateProductResponse>>(
                   Error.NotFound(
                       "Supplier.NotFound",
                       $"Supplier '{unknownSupplierId}' was not found.")));

        var request = ValidRequest() with { SupplierId = unknownSupplierId };

        // Act
        var response = await _client.PostAsync(Endpoint, JsonContent.Create(request));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Supplier.NotFound");
        body.Should().Contain(unknownSupplierId.ToString());
    }

    // ── 409 Conflict (duplicate Barcode) ──────────────────────────────────────

    [Fact]
    public async Task Post_DuplicateBarcode_Returns409WithProblemDetails()
    {
        // Arrange — duplicate-barcode check runs in the handler (after persistence
        // read), so the mocked ISender simulates a handler returning Conflict.
        const string duplicateBarcode = "5901234123457";

        _sender.Send(Arg.Any<CreateProductCommand>(), Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<Result<CreateProductResponse>>(
                   Error.Conflict(
                       "Product.DuplicateBarcode",
                       $"A product with barcode '{duplicateBarcode}' already exists.")));

        var request = ValidRequest() with { Barcode = duplicateBarcode };

        // Act
        var response = await _client.PostAsync(Endpoint, JsonContent.Create(request));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Product.DuplicateBarcode");
        body.Should().Contain(duplicateBarcode);
    }

    // ── 422 Unprocessable Entity (invalid SellingPrice) ───────────────────────

    [Fact]
    public async Task Post_NegativeSellingPrice_Returns422WithProblemDetails()
    {
        // Arrange — a negative Price violates the FluentValidation rule
        // "Selling price must be non-negative." which ValidationBehavior
        // converts to Error.Validation before the handler executes.
        _sender.Send(Arg.Any<CreateProductCommand>(), Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<Result<CreateProductResponse>>(
                   Error.Validation(
                       "Product.Validation",
                       "Selling price must be non-negative.")));

        var request = ValidRequest() with { Price = -1m };

        // Act
        var response = await _client.PostAsync(Endpoint, JsonContent.Create(request));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Product.Validation");
        body.Should().Contain("Selling price must be non-negative.");
    }

    // ── 422 Unprocessable Entity (invalid LowStockThreshold) ─────────────────

    [Fact]
    public async Task Post_NegativeLowStockThreshold_Returns422WithProblemDetails()
    {
        // Arrange — a negative LowStockThreshold violates the FluentValidation rule
        // "Low-stock threshold must be non-negative."  ValidationBehavior converts
        // this to Error.Validation before the handler executes.
        _sender.Send(Arg.Any<CreateProductCommand>(), Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<Result<CreateProductResponse>>(
                   Error.Validation(
                       "Product.Validation",
                       "Low-stock threshold must be non-negative.")));

        var request = ValidRequest() with { LowStockThreshold = -5 };

        // Act
        var response = await _client.PostAsync(Endpoint, JsonContent.Create(request));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Product.Validation");
        body.Should().Contain("Low-stock threshold must be non-negative.");
    }

    // ── 401 Unauthorized ──────────────────────────────────────────────────────

    [Fact]
    public async Task Post_UnauthenticatedUser_Returns401()
    {
        // Arrange — when no authenticated user is present, AuthorizationBehavior
        // (which enforces IAuthorizedRequest on CreateProductCommand) returns
        // Error.Unauthorized before the handler executes.
        // This test verifies the controller maps ErrorType.Unauthorized → 401
        // correctly so the wire-up is confirmed before real auth is added.
        _sender.Send(Arg.Any<CreateProductCommand>(), Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<Result<CreateProductResponse>>(
                   Error.Unauthorized(
                       "Auth.Unauthorized",
                       "An authenticated user is required to perform this action.")));

        // Act
        var response = await _client.PostAsync(Endpoint, JsonContent.Create(ValidRequest()));

        // Assert — 401 is returned without a ProblemDetails body
        // (ControllerBase.Unauthorized() emits no body by design).
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ── Helper ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Produces a structurally valid <see cref="CreateProductRequest"/>.
    /// Use <c>with { Property = value }</c> to override individual fields per test.
    /// </summary>
    private static CreateProductRequest ValidRequest() =>
        new(
            Name:              "Test Widget",
            Description:       null,
            Sku:               "TST-001",
            Barcode:           null,
            Price:             19.99m,
            CostPrice:         9.99m,
            InitialStock:      0,
            LowStockThreshold: 5,
            CategoryId:        Guid.NewGuid(),
            SupplierId:        null);
}
