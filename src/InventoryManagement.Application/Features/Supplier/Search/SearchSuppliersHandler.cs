using AutoMapper;
using AutoMapper.QueryableExtensions;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Supplier.Search;

/// <summary>
/// Handles <see cref="SearchSuppliersQuery"/>.
/// Matches the keyword case-insensitively against Name, ContactPerson, Email, and Phone.
/// Soft-deleted suppliers are excluded by the global query filter.
/// </summary>
public sealed class SearchSuppliersHandler
    : IQueryHandler<SearchSuppliersQuery, PagedResult<SearchSuppliersResponse>>
{
    private readonly IApplicationDbContext _context;
    private readonly IMapper               _mapper;

    public SearchSuppliersHandler(IApplicationDbContext context, IMapper mapper)
    {
        _context = context;
        _mapper  = mapper;
    }

    public async Task<Result<PagedResult<SearchSuppliersResponse>>> Handle(
        SearchSuppliersQuery query,
        CancellationToken    cancellationToken)
    {
        var normalised = query.Keyword.Trim().ToLowerInvariant();
        var pattern    = $"%{normalised}%";

        // PhoneNumber.Of() throws for non-E.164 strings; compute the string value
        // only when the keyword is a plausible phone number.
        string? phoneValue = null;
        try
        {
            var pn = InventoryManagement.Domain.ValueObjects.PhoneNumber.Of(normalised);
            phoneValue = pn.Value;
        }
        catch { /* keyword is not a valid E.164 phone number */ }

        var baseQuery = _context
            .RawSearchSuppliers($"""
                SELECT * FROM suppliers
                WHERE  is_deleted = false
                  AND (LOWER(name)    LIKE {pattern}
                   OR  LOWER(email)   LIKE {pattern}
                   OR  (contact_person IS NOT NULL AND LOWER(contact_person) LIKE {pattern})
                   OR  ({phoneValue} IS NOT NULL AND phone = {phoneValue}))
                """)
            .OrderBy(s => s.Name)
            .ThenBy(s => s.Id);

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var entities = await baseQuery
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var items = _mapper.Map<List<SearchSuppliersResponse>>(entities);

        return PagedResult<SearchSuppliersResponse>.Create(
            items, totalCount, query.PageNumber, query.PageSize);
    }
}
