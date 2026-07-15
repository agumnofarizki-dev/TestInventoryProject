namespace InventoryManagement.Application.UnitTests.Features.Product.Commands.CreateProduct;

/// <summary>
/// Unit tests for <see cref="CreateProductCommandValidator"/>.
///
/// Uses FluentValidation's <c>TestValidate</c> helper so each test receives a
/// typed <c>TestValidationResult</c> with precise per-property assertions.
/// The validator has no external dependencies and is constructed directly.
/// </summary>
public sealed class CreateProductCommandValidatorTests
{
    private readonly CreateProductValidator _validator = new();

    // ── Baseline ───────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_AllFieldsValid_PassesWithNoErrors()
    {
        _validator.TestValidate(ValidCommand())
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_NullOptionalFields_PassesWithNoErrors()
    {
        // Description, Barcode, and SupplierId are optional — null is accepted.
        // CostPrice is required at creation time (NotNull) and is non-null in ValidCommand().
        var command = ValidCommand() with
        {
            Description = null,
            Barcode     = null,
            SupplierId  = null,
        };
        _validator.TestValidate(command).ShouldNotHaveAnyValidationErrors();
    }

    // ── Name ───────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyOrWhitespaceName_FailsOnName(string name)
    {
        _validator.TestValidate(ValidCommand() with { Name = name })
            .ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public void Validate_NameExceedsMaxLength_FailsOnName()
    {
        _validator.TestValidate(ValidCommand() with { Name = new string('A', 201) })
            .ShouldHaveValidationErrorFor(x => x.Name);
    }

    // ── Description (optional, but not empty when provided) ───────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyOrWhitespaceDescriptionWhenProvided_FailsOnDescription(string description)
    {
        _validator.TestValidate(ValidCommand() with { Description = description })
            .ShouldHaveValidationErrorFor(x => x.Description);
    }

    [Fact]
    public void Validate_DescriptionExceedsMaxLength_FailsOnDescription()
    {
        _validator.TestValidate(ValidCommand() with { Description = new string('A', 1_001) })
            .ShouldHaveValidationErrorFor(x => x.Description);
    }

    // ── SKU ────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyOrWhitespaceSku_FailsOnSku(string sku)
    {
        _validator.TestValidate(ValidCommand() with { Sku = sku })
            .ShouldHaveValidationErrorFor(x => x.Sku);
    }

    [Fact]
    public void Validate_SkuWithSpaces_FailsOnSku()
    {
        _validator.TestValidate(ValidCommand() with { Sku = "SKU WITH SPACES" })
            .ShouldHaveValidationErrorFor(x => x.Sku);
    }

    [Fact]
    public void Validate_SkuWithSpecialCharacters_FailsOnSku()
    {
        // Only A-Za-z0-9, hyphen, and underscore are permitted.
        _validator.TestValidate(ValidCommand() with { Sku = "SKU@#!" })
            .ShouldHaveValidationErrorFor(x => x.Sku);
    }

    [Fact]
    public void Validate_SkuExceedsMaxLength_FailsOnSku()
    {
        _validator.TestValidate(ValidCommand() with { Sku = new string('A', Sku.MaxLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.Sku);
    }

    // ── Barcode (optional, but not empty when provided) ───────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyOrWhitespaceBarcodeWhenProvided_FailsOnBarcode(string barcode)
    {
        // The domain's Barcode.Of() throws on IsNullOrWhiteSpace.
        // The validator must catch this before the handler executes.
        _validator.TestValidate(ValidCommand() with { Barcode = barcode })
            .ShouldHaveValidationErrorFor(x => x.Barcode);
    }

    [Fact]
    public void Validate_BarcodeExceedsMaxLength_FailsOnBarcode()
    {
        _validator.TestValidate(ValidCommand() with { Barcode = new string('0', Barcode.MaxLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.Barcode);
    }

    // ── Price ──────────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_NegativePrice_FailsOnPrice()
    {
        _validator.TestValidate(ValidCommand() with { Price = -0.01m })
            .ShouldHaveValidationErrorFor(x => x.Price);
    }

    [Fact]
    public void Validate_ZeroPrice_Passes()
    {
        // Zero is a valid selling price (e.g., a free product).
        // CostPrice must also be zero so the cross-field rule (Price >= CostPrice) holds.
        _validator.TestValidate(ValidCommand() with { Price = 0m, CostPrice = 0m })
            .ShouldNotHaveValidationErrorFor(x => x.Price);
    }

    // ── CostPrice (optional) ──────────────────────────────────────────────────

    [Fact]
    public void Validate_NegativeCostPrice_FailsOnCostPrice()
    {
        _validator.TestValidate(ValidCommand() with { CostPrice = -1m })
            .ShouldHaveValidationErrorFor(x => x.CostPrice);
    }

    [Fact]
    public void Validate_ZeroCostPrice_Passes()
    {
        _validator.TestValidate(ValidCommand() with { CostPrice = 0m })
            .ShouldNotHaveValidationErrorFor(x => x.CostPrice);
    }

    // ── InitialStock ───────────────────────────────────────────────────────────

    [Fact]
    public void Validate_NegativeInitialStock_FailsOnInitialStock()
    {
        _validator.TestValidate(ValidCommand() with { InitialStock = -1 })
            .ShouldHaveValidationErrorFor(x => x.InitialStock);
    }

    [Fact]
    public void Validate_ZeroInitialStock_Passes()
    {
        _validator.TestValidate(ValidCommand() with { InitialStock = 0 })
            .ShouldNotHaveValidationErrorFor(x => x.InitialStock);
    }

    // ── LowStockThreshold ─────────────────────────────────────────────────────

    [Fact]
    public void Validate_NegativeLowStockThreshold_FailsOnLowStockThreshold()
    {
        _validator.TestValidate(ValidCommand() with { LowStockThreshold = -1 })
            .ShouldHaveValidationErrorFor(x => x.LowStockThreshold);
    }

    // ── CategoryId ────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_EmptyGuidCategoryId_FailsOnCategoryId()
    {
        _validator.TestValidate(ValidCommand() with { CategoryId = Guid.Empty })
            .ShouldHaveValidationErrorFor(x => x.CategoryId);
    }

    // ── SupplierId (optional, but not empty Guid when provided) ───────────────

    [Fact]
    public void Validate_EmptyGuidSupplierIdWhenProvided_FailsOnSupplierId()
    {
        // Guid.Empty would bypass the handler's existence-check and return a
        // misleading NotFound error.  The validator catches it first.
        _validator.TestValidate(ValidCommand() with { SupplierId = Guid.Empty })
            .ShouldHaveValidationErrorFor(x => x.SupplierId);
    }

    [Fact]
    public void Validate_ValidSupplierIdWhenProvided_Passes()
    {
        _validator.TestValidate(ValidCommand() with { SupplierId = Guid.NewGuid() })
            .ShouldNotHaveValidationErrorFor(x => x.SupplierId);
    }

    // ── Factory ───────────────────────────────────────────────────────────────

    /// <summary>Baseline command that passes all validation rules.</summary>
    private static CreateProductCommand ValidCommand() => new(
        Name:              "Test Widget",
        Description:       null,
        Sku:               "TST-001",
        Barcode:           null,
        Price:             19.99m,
        CostPrice:         9.99m,    // required by validator (NotNull)
        InitialStock:      0,        // must be zero per validator (Equal(0))
        LowStockThreshold: 2,
        CategoryId:        Guid.NewGuid(),
        SupplierId:        null);
}
