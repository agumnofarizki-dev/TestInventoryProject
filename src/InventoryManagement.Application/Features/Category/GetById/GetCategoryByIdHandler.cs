using AutoMapper;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Category.GetById;

/// <summary>
/// Handles <see cref="GetCategoryByIdQuery"/>.
/// Returns <c>Error.NotFound</c> when the category does not exist or is soft-deleted.
/// </summary>
public sealed class GetCategoryByIdHandler
    : IQueryHandler<GetCategoryByIdQuery, GetCategoryByIdResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly IMapper               _mapper;

    public GetCategoryByIdHandler(IApplicationDbContext context, IMapper mapper)
    {
        _context = context;
        _mapper  = mapper;
    }

    public async Task<Result<GetCategoryByIdResponse>> Handle(
        GetCategoryByIdQuery query,
        CancellationToken    cancellationToken)
    {
        var category = await _context.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == query.Id, cancellationToken);

        if (category is null)
            return Error.NotFound(
                "Category.NotFound",
                $"Category '{query.Id}' was not found.");

        return _mapper.Map<GetCategoryByIdResponse>(category);
    }
}
