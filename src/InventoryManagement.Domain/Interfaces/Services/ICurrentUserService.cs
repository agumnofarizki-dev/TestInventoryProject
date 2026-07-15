using InventoryManagement.Domain.Enums;

namespace InventoryManagement.Domain.Interfaces.Services;

/// <summary>
/// Provides the identity of the currently authenticated user to domain and
/// application services without coupling them to HttpContext.
/// Implemented in the API layer using IHttpContextAccessor.
/// </summary>
public interface ICurrentUserService
{
    /// <summary>null when the request is unauthenticated (anonymous endpoints).</summary>
    Guid? UserId { get; }

    string? UserName { get; }

    string? Email { get; }

    UserRole? Role { get; }

    bool IsAuthenticated { get; }
}
