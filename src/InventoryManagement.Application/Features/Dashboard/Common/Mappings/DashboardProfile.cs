using AutoMapper;
using InventoryManagement.Application.Features.Dashboard.GetLowStockProducts;

namespace InventoryManagement.Application.Features.Dashboard.Common.Mappings;

/// <summary>AutoMapper profile for Dashboard feature projections.</summary>
public sealed class DashboardProfile : Profile
{
    public DashboardProfile()
    {
        // ── Product → GetLowStockProductsResponse ─────────────────────────────
        // Used with ProjectTo<GetLowStockProductsResponse>() in GetLowStockProductsHandler.
        // StockDeficit and IsLowStock are computed inline; only the scalar columns needed
        // for the dashboard widget are selected — no related entities are loaded.
        CreateMap<Domain.Entities.Product, GetLowStockProductsResponse>()
            .ForMember(d => d.Sku,
                opt => opt.MapFrom(s => s.Sku.Value))
            .ForMember(d => d.Status,
                opt => opt.MapFrom(s => s.Status.ToString()))
            .ForMember(d => d.StockDeficit,
                opt => opt.MapFrom(s => s.LowStockThreshold - s.CurrentStock));
    }
}
