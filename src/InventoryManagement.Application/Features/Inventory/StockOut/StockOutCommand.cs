using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Inventory.StockOut;

/// <summary>
/// MediatR command for the Stock Out use case.
/// Decreases a product's CurrentStock and records the movement in InventoryTransactions.
/// </summary>
public sealed record StockOutCommand(
    Guid     ProductId,
    int      Quantity,
    string?  ReferenceNumber,
    string?  Notes
) : ICommand<StockOutResponse>, IAuthorizedRequest;
