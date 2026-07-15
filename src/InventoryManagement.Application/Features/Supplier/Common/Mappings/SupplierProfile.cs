using AutoMapper;
using InventoryManagement.Application.Features.Supplier.GetById;
using InventoryManagement.Application.Features.Supplier.GetSuppliers;
using InventoryManagement.Application.Features.Supplier.Search;

namespace InventoryManagement.Application.Features.Supplier.Common.Mappings;

/// <summary>
/// AutoMapper mappings for all Supplier feature slices.
///
/// <para>
/// Supplier has value-object properties (Email, Phone, Address) whose values
/// do not match the response record property names 1:1.  Explicit
/// <c>ForMember</c> calls flatten each value object to its scalar representation.
/// </para>
///
/// <para>
/// Response records used with <c>ProjectTo&lt;T&gt;()</c>
/// (<see cref="GetSuppliersResponse"/>, <see cref="SearchSuppliersResponse"/>)
/// use <c>init</c>-property style to satisfy the parameterless-constructor
/// requirement of EF Core's LINQ expression compiler.
/// </para>
/// </summary>
public sealed class SupplierProfile : Profile
{
    public SupplierProfile()
    {
        // ── Supplier → GetSupplierByIdResponse ────────────────────────────────
        // Positional record; mapped via IMapper.Map<T>() in the handler.
        CreateMap<Domain.Entities.Supplier, GetSupplierByIdResponse>()
            .ForMember(d => d.Email,             o => o.MapFrom(s => s.Email.Value))
            .ForMember(d => d.Phone,             o => o.MapFrom(s => s.Phone != null ? s.Phone.Value : null))
            .ForMember(d => d.AddressStreet,     o => o.MapFrom(s => s.Address != null ? s.Address.Street : null))
            .ForMember(d => d.AddressCity,       o => o.MapFrom(s => s.Address != null ? s.Address.City : null))
            .ForMember(d => d.AddressState,      o => o.MapFrom(s => s.Address != null ? s.Address.State : null))
            .ForMember(d => d.AddressPostalCode, o => o.MapFrom(s => s.Address != null ? s.Address.PostalCode : null))
            .ForMember(d => d.AddressCountry,    o => o.MapFrom(s => s.Address != null ? s.Address.Country : null));

        // ── Supplier → GetSuppliersResponse ──────────────────────────────────
        // init-property record; used with ProjectTo<T>() in GetSuppliersHandler.
        CreateMap<Domain.Entities.Supplier, GetSuppliersResponse>()
            .ForMember(d => d.Email, o => o.MapFrom(s => s.Email.Value))
            .ForMember(d => d.Phone, o => o.MapFrom(s => s.Phone != null ? s.Phone.Value : null));

        // ── Supplier → SearchSuppliersResponse ────────────────────────────────
        // init-property record; used with ProjectTo<T>() in SearchSuppliersHandler.
        CreateMap<Domain.Entities.Supplier, SearchSuppliersResponse>()
            .ForMember(d => d.Email, o => o.MapFrom(s => s.Email.Value))
            .ForMember(d => d.Phone, o => o.MapFrom(s => s.Phone != null ? s.Phone.Value : null));
    }
}
