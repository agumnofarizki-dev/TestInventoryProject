using AutoMapper;
using InventoryManagement.Application.Features.Category.GetById;
using InventoryManagement.Application.Features.Category.GetCategories;
using InventoryManagement.Application.Features.Category.Search;

namespace InventoryManagement.Application.Features.Category.Common.Mappings;

/// <summary>
/// AutoMapper mappings for all Category feature slices.
///
/// <para>
/// Category has no value-object properties, so all mappings use AutoMapper's
/// convention-based member resolution — property names match 1:1 between the
/// domain entity and the response records.  No explicit <c>ForMember</c> calls
/// are needed for any of the registered maps.
/// </para>
///
/// <para>
/// Response records used with <c>ProjectTo&lt;T&gt;()</c>
/// (<see cref="GetCategoriesResponse"/>, <see cref="SearchCategoriesResponse"/>)
/// use <c>init</c>-property style to satisfy the parameterless-constructor
/// requirement of EF Core's LINQ expression compiler.
/// </para>
/// </summary>
public sealed class CategoryProfile : Profile
{
    public CategoryProfile()
    {
        // ── Category → GetCategoryByIdResponse ───────────────────────────────
        // Positional record; mapped via IMapper.Map<T>() in the handler.
        // All property names match 1:1 — convention resolution handles them.
        CreateMap<Domain.Entities.Category, GetCategoryByIdResponse>();

        // ── Category → GetCategoriesResponse ─────────────────────────────────
        // init-property record; used with ProjectTo<T>() in GetCategoriesHandler.
        CreateMap<Domain.Entities.Category, GetCategoriesResponse>();

        // ── Category → SearchCategoriesResponse ──────────────────────────────
        // init-property record; used with ProjectTo<T>() in SearchCategoriesHandler.
        CreateMap<Domain.Entities.Category, SearchCategoriesResponse>();
    }
}
