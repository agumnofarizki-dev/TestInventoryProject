using InventoryManagement.Application.Common;
using InventoryManagement.Application.Common.Observability;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Inventory.StockAdjustment;

/// <summary>
/// Handles <see cref="StockAdjustmentCommand"/>.
///
/// <para>
/// Routes to <c>Product.StockIn()</c> for increases and <c>Product.StockOut()</c>
/// for decreases. The adjustment reason is stored in the <c>Notes</c> field of the
/// created InventoryTransaction.
/// </para>
/// </summary>
public sealed class StockAdjustmentHandler : ICommandHandler<StockAdjustmentCommand, StockAdjustmentResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUser          _currentUser;
    private readonly IDateTime             _dateTime;

    public StockAdjustmentHandler(
        IApplicationDbContext context,
        ICurrentUser          currentUser,
        IDateTime             dateTime)
    {
        _context     = context;
        _currentUser = currentUser;
        _dateTime    = dateTime;
    }

    public async Task<Result<StockAdjustmentResponse>> Handle(
        StockAdjustmentCommand command,
        CancellationToken      cancellationToken)
    {
        var product = await _context.Products
            .FirstOrDefaultAsync(p => p.Id == command.ProductId, cancellationToken);

        if (product is null)
            return Error.NotFound(
                "Product.NotFound",
                $"Product '{command.ProductId}' was not found.");

        var userId = _currentUser.UserId!.Value;
        var now    = _dateTime.UtcNow;

        Domain.Entities.InventoryTransaction transaction;

        if (command.IsIncrease)
        {
            transaction = product.StockIn(
                command.Quantity,
                supplierId:      null,
                referenceNumber: null,
                notes:           command.Reason,
                createdBy:       userId,
                timestamp:       now);
        }
        else
        {
            try
            {
                transaction = product.StockOut(
                    command.Quantity,
                    referenceNumber: null,
                    notes:           command.Reason,
                    createdBy:       userId,
                    timestamp:       now);
            }
            catch (InsufficientStockException ex)
            {
                return Error.Validation(
                    "Product.InsufficientStock",
                    $"Insufficient stock for adjustment. Requested: {ex.Requested}, Available: {ex.Available}.");
            }
        }

        _context.InventoryTransactions.Add(transaction);
        await _context.SaveChangesAsync(cancellationToken);

        if (command.IsIncrease)
            AppMetrics.StockIn.Add(command.Quantity);
        else
            AppMetrics.StockOut.Add(command.Quantity);

        return new StockAdjustmentResponse(
            transaction.Id,
            product.Id,
            transaction.ProductSku,
            transaction.ProductName,
            transaction.Type.ToString(),
            transaction.Quantity,
            transaction.StockBefore,
            transaction.StockAfter,
            transaction.TransactionDate);
    }
}
