using AutoMapper;
using InventoryManagement.Application.Features.Product.Common.Dtos;
using InventoryManagement.Application.Features.Product.GetById;
using InventoryManagement.Application.Features.Product.GetProducts;
using InventoryManagement.Application.Features.Product.Search;
using InventoryManagement.Domain.Entities;

namespace InventoryManagement.Application.Features.Product.Common.Mappings;

/// <summary>
/// AutoMapper mappings shared across all Product feature slices.
///
/// <para>
/// <strong>Registered mappings:</strong>
/// <list type="bullet">
///   <item><see cref="ProductImage"/> → <see cref="ProductImageDto"/></item>
///   <item><see cref="Domain.Entities.Product"/> → <see cref="ProductDto"/></item>
///   <item><see cref="Domain.Entities.Product"/> → <see cref="ProductDetailDto"/></item>
///   <item><see cref="Domain.Entities.Product"/> → <see cref="ProductListItemDto"/></item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Value-object unwrapping:</strong>
/// <list type="bullet">
///   <item><c>Sku.Value</c> → <c>string Sku</c></item>
///   <item><c>Barcode?.Value</c> → <c>string? Barcode</c></item>
///   <item><c>Price.Amount</c> → <c>decimal Price</c></item>
///   <item><c>CostPrice?.Amount</c> → <c>decimal? CostPrice</c></item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Computed members:</strong>
/// <list type="bullet">
///   <item><c>IsLowStock</c> — <c>CurrentStock &lt;= LowStockThreshold</c></item>
///   <item><c>Status</c> — <c>ProductStatus.ToString()</c> (string for API decoupling)</item>
///   <item><c>PrimaryImageUrl</c> — first image where <c>IsPrimary == true</c></item>
///   <item><c>Images</c> — ordered by <c>DisplayOrder</c></item>
/// </list>
/// </para>
///
/// <para>
/// Discovered and registered via the assembly-scan in
/// <c>DependencyInjection.AddApplication()</c>.
/// </para>
/// </summary>
public sealed class ProductProfile : Profile
{
    public ProductProfile()
    {
        // ── ProductImage → ProductImageDto ────────────────────────────────────
        // All property names match 1-to-1; AutoMapper convention handles the rest.
        // Must be declared before any map that references ProductImageDto as a
        // nested type (Product → ProductDetailDto).
        CreateMap<ProductImage, ProductImageDto>();

        // ── Product → ProductDto ──────────────────────────────────────────────
        CreateMap<Domain.Entities.Product, ProductDto>()
            .ForMember(d => d.Sku,
                opt => opt.MapFrom(s => s.Sku.Value))
            .ForMember(d => d.Barcode,
                opt => opt.MapFrom(s => s.Barcode != null ? s.Barcode.Value : null))
            .ForMember(d => d.Price,
                opt => opt.MapFrom(s => s.Price.Amount))
            .ForMember(d => d.CostPrice,
                opt => opt.MapFrom(s => s.CostPrice != null ? (decimal?)s.CostPrice.Amount : null))
            .ForMember(d => d.IsLowStock,
                opt => opt.MapFrom(s => s.CurrentStock <= s.LowStockThreshold))
            .ForMember(d => d.Status,
                opt => opt.MapFrom(s => s.Status.ToString()));

        // ── Product → ProductDetailDto ────────────────────────────────────────
        // Same value-object unwrapping as ProductDto, plus:
        //   Images — ordered collection mapped via the ProductImage → ProductImageDto map.
        //   CreatedBy / UpdatedBy — direct Guid properties from AuditableEntity.
        CreateMap<Domain.Entities.Product, ProductDetailDto>()
            .ForMember(d => d.Sku,
                opt => opt.MapFrom(s => s.Sku.Value))
            .ForMember(d => d.Barcode,
                opt => opt.MapFrom(s => s.Barcode != null ? s.Barcode.Value : null))
            .ForMember(d => d.Price,
                opt => opt.MapFrom(s => s.Price.Amount))
            .ForMember(d => d.CostPrice,
                opt => opt.MapFrom(s => s.CostPrice != null ? (decimal?)s.CostPrice.Amount : null))
            .ForMember(d => d.IsLowStock,
                opt => opt.MapFrom(s => s.CurrentStock <= s.LowStockThreshold))
            .ForMember(d => d.Status,
                opt => opt.MapFrom(s => s.Status.ToString()))
            .ForMember(d => d.Images,
                opt => opt.MapFrom(s => s.Images.OrderBy(i => i.DisplayOrder).ToList()));

        // ── Product → ProductListItemDto ──────────────────────────────────────
        // Lean projection; deliberately omits description, barcode, cost price,
        // supplier and audit fields — see ProductListItemDto for rationale.
        // PrimaryImageUrl resolves to the first image with IsPrimary == true,
        // or null when no images are assigned.
        CreateMap<Domain.Entities.Product, ProductListItemDto>()
            .ForMember(d => d.Sku,
                opt => opt.MapFrom(s => s.Sku.Value))
            .ForMember(d => d.Price,
                opt => opt.MapFrom(s => s.Price.Amount))
            .ForMember(d => d.IsLowStock,
                opt => opt.MapFrom(s => s.CurrentStock <= s.LowStockThreshold))
            .ForMember(d => d.Status,
                opt => opt.MapFrom(s => s.Status.ToString()))
            .ForMember(d => d.PrimaryImageUrl,
                opt => opt.MapFrom(s =>
                    s.Images
                     .Where(i => i.IsPrimary)
                     .Select(i => i.ImageUrl)
                     .FirstOrDefault()));

        // ── Product → GetProductByIdResponse ─────────────────────────────────
        // Same value-object unwrapping as ProductDetailDto, registered here
        // because ProductProfile is the single mapping hub for all Product reads.
        CreateMap<Domain.Entities.Product, GetProductByIdResponse>()
            .ForMember(d => d.Sku,
                opt => opt.MapFrom(s => s.Sku.Value))
            .ForMember(d => d.Barcode,
                opt => opt.MapFrom(s => s.Barcode != null ? s.Barcode.Value : null))
            .ForMember(d => d.Price,
                opt => opt.MapFrom(s => s.Price.Amount))
            .ForMember(d => d.CostPrice,
                opt => opt.MapFrom(s => s.CostPrice != null ? (decimal?)s.CostPrice.Amount : null))
            .ForMember(d => d.IsLowStock,
                opt => opt.MapFrom(s => s.CurrentStock <= s.LowStockThreshold))
            .ForMember(d => d.Status,
                opt => opt.MapFrom(s => s.Status.ToString()))
            .ForMember(d => d.Images,
                opt => opt.MapFrom(s => s.Images.OrderBy(i => i.DisplayOrder).ToList()));

        // ── Product → GetProductsResponse ─────────────────────────────────────
        // Lean list-item projection used with ProjectTo<GetProductsResponse>().
        // PrimaryImageUrl resolves via a correlated subquery (EF Core translates
        // the LINQ Where+Select+FirstOrDefault to SQL automatically).
        CreateMap<Domain.Entities.Product, GetProductsResponse>()
            .ForMember(d => d.Sku,
                opt => opt.MapFrom(s => s.Sku.Value))
            .ForMember(d => d.Price,
                opt => opt.MapFrom(s => s.Price.Amount))
            .ForMember(d => d.IsLowStock,
                opt => opt.MapFrom(s => s.CurrentStock <= s.LowStockThreshold))
            .ForMember(d => d.Status,
                opt => opt.MapFrom(s => s.Status.ToString()))
            .ForMember(d => d.PrimaryImageUrl,
                opt => opt.MapFrom(s =>
                    s.Images
                     .Where(i => i.IsPrimary)
                     .Select(i => i.ImageUrl)
                     .FirstOrDefault()));

        // ── Product → SearchProductsResponse ──────────────────────────────────
        // Search result projection.  Barcode is included so callers can display
        // the matched field; images are omitted per the search feature contract.
        CreateMap<Domain.Entities.Product, SearchProductsResponse>()
            .ForMember(d => d.Sku,
                opt => opt.MapFrom(s => s.Sku.Value))
            .ForMember(d => d.Barcode,
                opt => opt.MapFrom(s => s.Barcode != null ? s.Barcode.Value : null))
            .ForMember(d => d.Price,
                opt => opt.MapFrom(s => s.Price.Amount))
            .ForMember(d => d.IsLowStock,
                opt => opt.MapFrom(s => s.CurrentStock <= s.LowStockThreshold))
            .ForMember(d => d.Status,
                opt => opt.MapFrom(s => s.Status.ToString()));
    }
}
