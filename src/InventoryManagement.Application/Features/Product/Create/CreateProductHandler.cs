using AutoMapper;
using InventoryManagement.Application.CacheKeys;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Common.Observability;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Product.Create;

/// <summary>
/// Handles <see cref="CreateProductCommand"/> and returns
/// <see cref="Result{CreateProductResponse}"/> on success.
///
/// <para>
/// <strong>Orchestration steps:</strong>
/// <list type="number">
///   <item>Verify the referenced <c>Category</c> exists.</item>
///   <item>Verify the referenced <c>Supplier</c> exists when provided.</item>
///   <item>Verify the requested SKU is unique across active products.</item>
///   <item>Verify the requested Barcode is unique when provided.</item>
///   <item>Map the command to a <c>Product</c> aggregate via AutoMapper.
///         <see cref="CreateProductTypeConverter"/> constructs value objects and
///         resolves <c>ICurrentUser</c> / <c>IDateTime</c> from the DI container.</item>
///   <item>Persist the aggregate and save.</item>
///   <item>Return <see cref="CreateProductResponse"/> with the new product id.</item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Failure contract:</strong> all expected business failures are returned as
/// a failed <see cref="Result"/> carrying a structured <see cref="Error"/> — no
/// exceptions are thrown for domain-level violations. Unexpected infrastructure errors
/// propagate and are caught by <c>UnhandledExceptionBehavior</c>.
/// </para>
///
/// <para>
/// <strong>Domain events:</strong> domain events queued on the aggregate during
/// construction are intentionally not published here. Publishing will be added once
/// the event-dispatcher infrastructure is in place.
/// </para>
/// </summary>
public sealed class CreateProductHandler
    : ICommandHandler<CreateProductCommand, CreateProductResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly IMapper               _mapper;
    private readonly ICacheService         _cache;

    public CreateProductHandler(IApplicationDbContext context, IMapper mapper, ICacheService cache)
    {
        _context = context;
        _mapper  = mapper;
        _cache   = cache;
    }

    public async Task<Result<CreateProductResponse>> Handle(
        CreateProductCommand  command,
        CancellationToken     cancellationToken)
    {
        // ── 1. Category must exist ────────────────────────────────────────────
        var categoryExists = await _context.Categories
            .AnyAsync(c => c.Id == command.CategoryId, cancellationToken);

        if (!categoryExists)
            return Error.NotFound(
                "Category.NotFound",
                $"Category '{command.CategoryId}' was not found.");

        // ── 2. Supplier must exist when provided ──────────────────────────────
        if (command.SupplierId.HasValue)
        {
            var supplierExists = await _context.Suppliers
                .AnyAsync(s => s.Id == command.SupplierId.Value, cancellationToken);

            if (!supplierExists)
                return Error.NotFound(
                    "Supplier.NotFound",
                    $"Supplier '{command.SupplierId.Value}' was not found.");
        }

        // ── 3. SKU must be unique across active products ──────────────────────
        // Normalise before comparing so that "widget-001" and "WIDGET-001"
        // are treated as the same SKU, matching Sku.Of()'s upper-case storage.
        var normalisedSku = command.Sku.Trim().ToUpperInvariant();

        var skuTaken = await _context.Products
            .AnyAsync(p => p.Sku.Value == normalisedSku, cancellationToken);

        if (skuTaken)
            return Error.Conflict(
                "Product.DuplicateSku",
                $"A product with SKU '{normalisedSku}' already exists.");

        // ── 4. Barcode must be unique when provided ───────────────────────────
        if (command.Barcode is not null)
        {
            var normalisedBarcode = command.Barcode.Trim();

            var barcodeTaken = await _context.Products
                .AnyAsync(
                    p => p.Barcode != null && p.Barcode.Value == normalisedBarcode,
                    cancellationToken);

            if (barcodeTaken)
                return Error.Conflict(
                    "Product.DuplicateBarcode",
                    $"A product with barcode '{normalisedBarcode}' already exists.");
        }

        // ── 5. Map command → Product aggregate ───────────────────────────────
        // CreateProductTypeConverter (registered in CreateProductMappingProfile)
        // builds all value objects and injects ICurrentUser / IDateTime so this
        // handler has no direct dependency on those infrastructure services.
        var product = _mapper.Map<Domain.Entities.Product>(command);

        // ── 6. Persist ────────────────────────────────────────────────────────
        _context.Products.Add(product);
        await _context.SaveChangesAsync(cancellationToken);

        // ── 7. Invalidate list caches ─────────────────────────────────────────
        // A new product changes every paged list response.
        await ProductCacheKeys.InvalidateListsAsync(_cache, cancellationToken);

        // ── 8. Return ─────────────────────────────────────────────────────────
        AppMetrics.ProductsCreated.Add(1);
        return new CreateProductResponse(product.Id);
    }
}
