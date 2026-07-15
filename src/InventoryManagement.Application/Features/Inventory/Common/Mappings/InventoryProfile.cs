using AutoMapper;
using InventoryManagement.Application.Features.Inventory.GetCurrentStock;
using InventoryManagement.Application.Features.Inventory.GetStockHistory;

namespace InventoryManagement.Application.Features.Inventory.Common.Mappings;

/// <summary>AutoMapper profile for Inventory feature projections.</summary>
public sealed class InventoryProfile : Profile
{
    public InventoryProfile()
    {
        // ── Product → GetCurrentStockResponse ─────────────────────────────────
        CreateMap<Domain.Entities.Product, GetCurrentStockResponse>()
            .ForMember(d => d.Sku,
                opt => opt.MapFrom(s => s.Sku.Value))
            .ForMember(d => d.Status,
                opt => opt.MapFrom(s => s.Status.ToString()))
            .ForMember(d => d.IsLowStock,
                opt => opt.MapFrom(s => s.CurrentStock <= s.LowStockThreshold));

        // ── InventoryTransaction → GetStockHistoryResponse ────────────────────
        CreateMap<Domain.Entities.InventoryTransaction, GetStockHistoryResponse>()
            .ForMember(d => d.Type,
                opt => opt.MapFrom(s => s.Type.ToString()));
    }
}
