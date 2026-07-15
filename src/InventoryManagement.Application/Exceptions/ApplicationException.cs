namespace InventoryManagement.Application.Exceptions;

/// <summary>
/// Base class for all exceptions raised by the Application layer.
///
/// <para>
/// All domain-specific exceptions in this layer inherit from
/// <see cref="ApplicationException"/> so that the API exception-handling
/// middleware can catch them with a single base-type filter, then dispatch
/// to the appropriate HTTP status code based on the concrete type.
/// </para>
///
/// <para>
/// Concrete subtypes:
/// <list type="bullet">
///   <item><see cref="NotFoundException"/> — HTTP 404</item>
///   <item><see cref="ValidationException"/> — HTTP 422</item>
///   <item><see cref="ConflictException"/> — HTTP 409</item>
///   <item><see cref="ForbiddenException"/> — HTTP 403</item>
///   <item><see cref="UnauthorizedException"/> — HTTP 401</item>
/// </list>
/// </para>
/// </summary>
public abstract class ApplicationException : Exception
{
    protected ApplicationException(string message)
        : base(message) { }

    protected ApplicationException(string message, Exception innerException)
        : base(message, innerException) { }
}
