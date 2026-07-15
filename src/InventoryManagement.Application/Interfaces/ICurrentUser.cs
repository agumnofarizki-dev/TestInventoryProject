namespace InventoryManagement.Application.Interfaces;

/// <summary>
/// Provides access to identity claims for the currently authenticated user.
///
/// <para>
/// Inject this interface into command and query handlers instead of reaching
/// directly into <c>HttpContext</c>, keeping the Application layer free of any
/// ASP.NET Core dependency. The Infrastructure (or API) layer provides the
/// implementation that reads from <c>IHttpContextAccessor</c>.
/// </para>
/// </summary>
public interface ICurrentUser
{
    /// <summary>
    /// The <see cref="Guid"/> of the authenticated user, or <c>null</c> when
    /// the request is anonymous.
    /// </summary>
    Guid? UserId { get; }

    /// <summary>
    /// The username (login name) of the authenticated user, or <c>null</c> when
    /// the request is anonymous.
    /// </summary>
    string? UserName { get; }

    /// <summary>
    /// The email address of the authenticated user, or <c>null</c> when
    /// the request is anonymous or the claim is absent.
    /// </summary>
    string? Email { get; }

    /// <summary>The roles assigned to the authenticated user.</summary>
    IReadOnlyList<string> Roles { get; }

    /// <summary>
    /// <c>true</c> when a valid, authenticated identity is present on the request.
    /// </summary>
    bool IsAuthenticated { get; }

    /// <summary>
    /// Returns <c>true</c> when the current user has the specified <paramref name="role"/>.
    /// </summary>
    bool IsInRole(string role);
}
