using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Inventory.StockAdjustment;

/// <summary>
/// MediatR command for the Stock Adjustment use case.
/// Adjusts a product's CurrentStock up or down by a specific quantity with a mandatory reason.
/// Internally delegates to Product.StockIn (increase) or Product.StockOut (decrease).
/// </summary>
public sealed record StockAdjustmentCommand(
    Guid    ProductId,
    int     Quantity,
    bool    IsIncrease,
    string  Reason
) : ICommand<StockAdjustmentResponse>, IAuthorizedRequest;
