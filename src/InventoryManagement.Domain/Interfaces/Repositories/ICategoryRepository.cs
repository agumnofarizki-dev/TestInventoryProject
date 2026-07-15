using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Entities;

namespace InventoryManagement.Domain.Interfaces.Repositories;

public interface ICategoryRepository : IRepository<Category>
{
    Task<Category?> GetByNameAsync(string name, CancellationToken cancellationToken = default);

    Task<bool> IsNameTakenAsync(string name, Guid? excludeCategoryId = null, CancellationToken cancellationToken = default);

    Task<bool> HasActiveProductsAsync(Guid categoryId, CancellationToken cancellationToken = default);

    Task<PagedResult<Category>> GetPagedAsync(
        string? searchTerm,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
