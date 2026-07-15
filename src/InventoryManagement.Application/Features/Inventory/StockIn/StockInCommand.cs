using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Inventory.StockIn;

/// <summary>
/// MediatR command for the Stock In use case.
/// Increases a product's CurrentStock and records the movement in InventoryTransactions.
/// </summary>
public sealed record StockInCommand(
    Guid     ProductId,
    int      Quantity,
    Guid?    SupplierId,
    string?  ReferenceNumber,
    string?  Notes
) : ICommand<StockInResponse>, IAuthorizedRequest;
