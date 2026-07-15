using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Entities;

namespace InventoryManagement.Domain.Interfaces.Repositories;

public interface ISupplierRepository : IRepository<Supplier>
{
    Task<Supplier?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);

    Task<bool> IsEmailTakenAsync(string email, Guid? excludeSupplierId = null, CancellationToken cancellationToken = default);

    Task<bool> HasActiveProductsAsync(Guid supplierId, CancellationToken cancellationToken = default);

    Task<PagedResult<Supplier>> GetPagedAsync(
        string? searchTerm,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
