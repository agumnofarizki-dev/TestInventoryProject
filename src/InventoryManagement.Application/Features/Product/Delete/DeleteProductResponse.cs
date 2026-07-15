namespace InventoryManagement.Application.Features.Product.Delete;

/// <summary>
/// Payload returned by the Delete Product use case on success.
///
/// <para>
/// A response body is returned instead of the bare HTTP 204 No Content so that:
/// <list type="bullet">
///   <item>Clients receive a machine-readable confirmation with the id of the
///         resource that was deleted — useful when the id was resolved from a
///         different identifier (e.g. SKU search → delete).</item>
///   <item>API gateways and audit middleware can log the deletion event from the
///         response body without re-querying the database.</item>
///   <item>Swagger generates a typed schema for the 200 response rather than
///         documenting it as "no content".</item>
/// </list>
/// </para>
/// </summary>
public sealed record DeleteProductResponse(
    /// <summary>Identifier of the product that was soft-deleted.</summary>
    Guid Id,

    /// <summary>Human-readable confirmation message.</summary>
    string Message
);
