using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Entities;

namespace InventoryManagement.Domain.Interfaces.Repositories;

/// <summary>
/// User-specific query contract for business-domain lookups.
///
/// Note: ApplicationUser does not inherit BaseEntity (it inherits IdentityUser&lt;Guid&gt;),
/// so this interface is standalone rather than extending IRepository&lt;ApplicationUser&gt;.
/// Identity CRUD operations (create, update, delete) go through UserManager&lt;ApplicationUser&gt;
/// registered in Infrastructure. This interface covers read/query operations that
/// UserManager does not expose (pagination, token-based lookup, etc.).
/// </summary>
public interface IUserRepository
{
    Task<ApplicationUser?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ApplicationUser?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads the ApplicationUser together with its RefreshTokens collection.
    /// Required by the token rotation use-case where we need to inspect
    /// the token family before issuing a new token.
    /// </summary>
    Task<ApplicationUser?> GetByRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task<bool> IsEmailTakenAsync(string email, CancellationToken cancellationToken = default);

    Task<PagedResult<ApplicationUser>> GetPagedAsync(
        string? searchTerm,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
