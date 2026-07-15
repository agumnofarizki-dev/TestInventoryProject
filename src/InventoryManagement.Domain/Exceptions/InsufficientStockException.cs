namespace InventoryManagement.Domain.Exceptions;

/// <summary>
/// Thrown inside Product.StockOut when the requested quantity would push
/// CurrentStock below zero.
///
/// Separated from BusinessRuleException so the API layer can provide a
/// specific 422 Unprocessable Entity response with a tailored error message
/// including the available stock.
/// </summary>
public sealed class InsufficientStockException : BusinessRuleException
{
    public Guid ProductId { get; }
    public int Requested { get; }
    public int Available { get; }

    public InsufficientStockException(Guid productId, int requested, int available)
        : base($"Insufficient stock for product '{productId}'. " +
               $"Requested: {requested}, Available: {available}.")
    {
        ProductId = productId;
        Requested = requested;
        Available = available;
    }
}
