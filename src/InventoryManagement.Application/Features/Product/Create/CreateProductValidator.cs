using FluentValidation;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.Application.Features.Product.Create;

/// <summary>
/// FluentValidation validator for <see cref="CreateProductCommand"/>.
///
/// <para>
/// Discovered automatically by <c>services.AddValidatorsFromAssembly()</c> and invoked
/// by <c>ValidationBehavior</c> before the handler executes.
/// </para>
///
/// <para>
/// <strong>Rule boundary — what belongs here:</strong><br/>
/// Input validation only — shape and format checks that require no I/O: required fields,
/// length limits, regex patterns, numeric constraints, and cross-field comparisons.
/// These rules fire before the command reaches the handler, fail fast, and return a
/// structured <c>Error.Validation</c> without any database round-trip.
/// </para>
///
/// <para>
/// <strong>What does NOT belong here:</strong><br/>
/// Business validation that requires database reads — duplicate SKU check, category
/// existence, supplier existence. Those checks live inside
/// <see cref="CreateProductHandler"/> where a <c>DbContext</c> is available.
/// </para>
/// </summary>
public sealed class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductValidator()
    {
        ApplyNameRules();
        ApplyDescriptionRules();
        ApplySkuRules();
        ApplyBarcodeRules();
        ApplyPriceRules();
        ApplyStockRules();
        ApplyCategoryRules();
        ApplySupplierRules();
    }

    // ── Name ──────────────────────────────────────────────────────────────────
    private void ApplyNameRules()
    {
        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
                .WithMessage("Product name is required.")
            .MaximumLength(200)
                .WithMessage("Product name must not exceed 200 characters.");
    }

    // ── Description ───────────────────────────────────────────────────────────
    private void ApplyDescriptionRules()
    {
        RuleFor(x => x.Description)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
                .WithMessage("Description must not be empty when provided.")
            .MaximumLength(1_000)
                .WithMessage("Description must not exceed 1 000 characters.")
            .When(x => x.Description is not null);
    }

    // ── SKU ───────────────────────────────────────────────────────────────────
    // Uniqueness is enforced in the handler, not here.
    private void ApplySkuRules()
    {
        RuleFor(x => x.Sku)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
                .WithMessage("SKU is required.")
            .MaximumLength(Sku.MaxLength)
                .WithMessage($"SKU must not exceed {Sku.MaxLength} characters.")
            .Must(static sku => sku == sku.Trim())
                .WithMessage("SKU must not contain leading or trailing whitespace.")
            .Matches(@"^[A-Za-z0-9\-_]+$")
                .WithMessage("SKU must contain only letters, digits, hyphens, and underscores.");
    }

    // ── Barcode ───────────────────────────────────────────────────────────────
    // Optional; whitespace-only strings are rejected so Barcode.Of() never throws.
    private void ApplyBarcodeRules()
    {
        RuleFor(x => x.Barcode)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
                .WithMessage("Barcode must not be empty when provided.")
            .MaximumLength(Barcode.MaxLength)
                .WithMessage($"Barcode must not exceed {Barcode.MaxLength} characters.")
            .When(x => x.Barcode is not null);
    }

    // ── Prices ────────────────────────────────────────────────────────────────
    // CostPrice is required at creation time; SellingPrice >= CostPrice so the
    // product is never priced below cost on the first save.
    private void ApplyPriceRules()
    {
        RuleFor(x => x.CostPrice)
            .Cascade(CascadeMode.Stop)
            .NotNull()
                .WithMessage("Cost price is required.")
            .GreaterThanOrEqualTo(0m)
                .WithMessage("Cost price must be non-negative.");

        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(0m)
                .WithMessage("Selling price must be non-negative.");

        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(x => x.CostPrice!.Value)
                .WithMessage("Selling price must be greater than or equal to the cost price.")
            .When(x => x.CostPrice.HasValue);
    }

    // ── Stock ─────────────────────────────────────────────────────────────────
    // InitialStock MUST be 0 — all stock movements go through InventoryTransaction
    // to maintain a full audit trail. A non-zero opening quantity would bypass that.
    private void ApplyStockRules()
    {
        RuleFor(x => x.InitialStock)
            .Equal(0)
                .WithMessage(
                    "Initial stock must be zero when creating a new product. " +
                    "Add stock through stock-in transactions after creation.");

        RuleFor(x => x.LowStockThreshold)
            .GreaterThanOrEqualTo(0)
                .WithMessage("Low-stock threshold must be non-negative.");
    }

    // ── Category ──────────────────────────────────────────────────────────────
    // Guid.Empty is not a valid entity reference; existence is verified in the handler.
    private void ApplyCategoryRules()
    {
        RuleFor(x => x.CategoryId)
            .NotEmpty()
                .WithMessage("Category is required.");
    }

    // ── Supplier ──────────────────────────────────────────────────────────────
    // Optional; Guid.Empty is rejected to avoid a misleading "not found" error
    // when the caller accidentally sends the zero GUID instead of omitting the field.
    private void ApplySupplierRules()
    {
        RuleFor(x => x.SupplierId)
            .NotEqual(Guid.Empty)
                .WithMessage("Supplier id must not be an empty GUID when provided.")
            .When(x => x.SupplierId.HasValue);
    }
}
