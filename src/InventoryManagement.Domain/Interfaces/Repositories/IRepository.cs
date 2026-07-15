using InventoryManagement.Domain.Common;

namespace InventoryManagement.Domain.Interfaces.Repositories;

/// <summary>
/// Generic repository contract used by the Application layer.
/// Implementations live in Infrastructure and use Ardalis.Specification
/// for composable query predicates.
///
/// TEntity is constrained to BaseEntity to ensure repositories only operate
/// on domain entities (not arbitrary DTOs or view models).
/// </summary>
public interface IRepository<TEntity> where TEntity : BaseEntity
{
    Task<TEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TEntity>> GetAllAsync(CancellationToken cancellationToken = default);

    Task AddAsync(TEntity entity, CancellationToken cancellationToken = default);

    Task UpdateAsync(TEntity entity, CancellationToken cancellationToken = default);

    Task DeleteAsync(TEntity entity, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
}
