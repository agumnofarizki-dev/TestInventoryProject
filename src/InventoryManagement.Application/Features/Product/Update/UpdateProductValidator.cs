using FluentValidation;
using InventoryManagement.Domain.Enums;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.Application.Features.Product.Update;

/// <summary>
/// FluentValidation validator for <see cref="UpdateProductCommand"/>.
///
/// <para>
/// Discovered automatically by <c>services.AddValidatorsFromAssembly()</c> and
/// invoked by <c>ValidationBehavior</c> before the handler executes.  Failures
/// are returned as <c>Result.Failure(Error.Validation(...))</c> — no exception,
/// no database round-trip.
/// </para>
///
/// <para>
/// <strong>Scope — input validation only:</strong><br/>
/// Every rule here can be evaluated purely from the command data itself.  There
/// are no I/O calls, no database lookups, and no cross-aggregate reads.
/// Rules that require a database (product existence, SKU uniqueness, category
/// presence, supplier presence) belong in <see cref="UpdateProductHandler"/>.
/// </para>
///
/// <para>
/// <strong>Design note — cross-field price rule:</strong><br/>
/// <c>SellingPrice &gt;= PurchasePrice</c> is a cross-field rule that is
/// cheaply computable from the command alone and is expressed here rather
/// than in the handler.  The validator runs before the handler, so the handler
/// can trust that the price invariant is already satisfied on entry.
/// </para>
/// </summary>
public sealed class UpdateProductValidator : AbstractValidator<UpdateProductCommand>
{
    /// <summary>
    /// Set of valid status strings accepted by the API.
    /// Defined as a static readonly to avoid repeated enum-name lookups
    /// on every validation call.
    /// </summary>
    private static readonly IReadOnlySet<string> ValidStatuses =
        new HashSet<string>(StringComparer.Ordinal)
        {
            nameof(ProductStatus.Active),
            nameof(ProductStatus.Inactive),
            nameof(ProductStatus.Discontinued)
        };

    public UpdateProductValidator()
    {
        ApplyIdRules();
        ApplyNameRules();
        ApplyDescriptionRules();
        ApplySkuRules();
        ApplyBarcodeRules();
        ApplyPriceRules();
        ApplyMinimumStockRules();
        ApplyCategoryRules();
        ApplyStatusRules();
    }

    // ── Id ────────────────────────────────────────────────────────────────────

    private void ApplyIdRules()
    {
        RuleFor(x => x.Id)
            .NotEmpty()
                .WithMessage("Product Id is required.");
    }

    // ── Name ─────────────────────────────────────────────────────────────────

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

    private void ApplySkuRules()
    {
        RuleFor(x => x.Sku)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
                .WithMessage("SKU is required.")
            .MaximumLength(Sku.MaxLength)
                .WithMessage($"SKU must not exceed {Sku.MaxLength} characters.")
            .Matches(@"^[A-Za-z0-9\-_]+$")
                .WithMessage("SKU must contain only letters, digits, hyphens, and underscores.");
    }

    // ── Barcode ───────────────────────────────────────────────────────────────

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

    // ── Price ─────────────────────────────────────────────────────────────────
    // Both prices are validated together because SellingPrice >= PurchasePrice
    // is a cross-field constraint.

    private void ApplyPriceRules()
    {
        // PurchasePrice (cost price) — validate first so its value is trusted
        // when the cross-field rule on SellingPrice runs.
        RuleFor(x => x.PurchasePrice)
            .GreaterThanOrEqualTo(0m)
                .WithMessage("Purchase price must be 0 or greater.")
            .When(x => x.PurchasePrice.HasValue);

        // SellingPrice must be non-negative ...
        RuleFor(x => x.SellingPrice)
            .GreaterThanOrEqualTo(0m)
                .WithMessage("Selling price must be 0 or greater.");

        // ... and must be >= PurchasePrice when PurchasePrice is provided.
        RuleFor(x => x.SellingPrice)
            .GreaterThanOrEqualTo(x => x.PurchasePrice!.Value)
                .WithMessage("Selling price must be greater than or equal to the purchase price.")
            .When(x => x.PurchasePrice.HasValue);
    }

    // ── MinimumStock ──────────────────────────────────────────────────────────

    private void ApplyMinimumStockRules()
    {
        RuleFor(x => x.MinimumStock)
            .GreaterThanOrEqualTo(0)
                .WithMessage("Minimum stock must be 0 or greater.");
    }

    // ── CategoryId ────────────────────────────────────────────────────────────

    private void ApplyCategoryRules()
    {
        RuleFor(x => x.CategoryId)
            .NotEmpty()
                .WithMessage("Category is required.");
    }

    // ── Status ────────────────────────────────────────────────────────────────

    private void ApplyStatusRules()
    {
        RuleFor(x => x.Status)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
                .WithMessage("Status is required.")
            .Must(s => ValidStatuses.Contains(s))
                .WithMessage(
                    $"Status must be one of: {string.Join(", ", ValidStatuses)}.");
    }
}
