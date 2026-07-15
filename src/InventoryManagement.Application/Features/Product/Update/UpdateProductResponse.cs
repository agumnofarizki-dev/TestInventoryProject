namespace InventoryManagement.Application.Features.Product.Update;

/// <summary>
/// Returned by <see cref="UpdateProductHandler"/> on a successful update.
///
/// <para>
/// Returns the product identifier so that clients can confirm which record
/// was mutated — useful for audit trails in the UI and in automated tests
/// without a follow-up GET request.
/// </para>
///
/// <para>
/// <see cref="Message"/> is a human-readable confirmation that can be displayed
/// directly in a notification or logged by the caller.  It is intentionally
/// generic so it does not leak internal state (e.g., which specific fields
/// changed) which would couple the message format to handler internals.
/// </para>
/// </summary>
public sealed record UpdateProductResponse(
    /// <summary>
    /// The unique identifier of the product that was updated.
    /// Matches the <c>Id</c> supplied in the original request.
    /// </summary>
    Guid Id,

    /// <summary>Human-readable confirmation message.</summary>
    string Message
);
