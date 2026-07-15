using InventoryManagement.Application.Common;
using InventoryManagement.Application.Common.Observability;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Inventory.StockOut;

/// <summary>
/// Handles <see cref="StockOutCommand"/>.
///
/// <para>
/// <strong>Steps:</strong>
/// <list type="number">
///   <item>Load the target product (soft-deleted products are excluded by the global query filter).</item>
///   <item>Delegate to <c>Product.StockOut()</c>, which decreases CurrentStock and creates an InventoryTransaction.
///         If the requested quantity exceeds available stock, the domain throws <see cref="InsufficientStockException"/>
///         which is caught here and surfaced as a 422 Validation error.</item>
///   <item>Persist both the updated Product and the new InventoryTransaction with a single SaveChangesAsync call.</item>
/// </list>
/// </para>
/// </summary>
public sealed class StockOutHandler : ICommandHandler<StockOutCommand, StockOutResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUser          _currentUser;
    private readonly IDateTime             _dateTime;

    public StockOutHandler(
        IApplicationDbContext context,
        ICurrentUser          currentUser,
        IDateTime             dateTime)
    {
        _context     = context;
        _currentUser = currentUser;
        _dateTime    = dateTime;
    }

    public async Task<Result<StockOutResponse>> Handle(
        StockOutCommand   command,
        CancellationToken cancellationToken)
    {
        for (int attempt = 0; ; attempt++)
        {
            _context.ClearChangeTracker();

            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == command.ProductId, cancellationToken);

            if (product is null)
                return Error.NotFound(
                    "Product.NotFound",
                    $"Product '{command.ProductId}' was not found.");

            var userId = _currentUser.UserId!.Value;
            var now    = _dateTime.UtcNow;

            Domain.Entities.InventoryTransaction transaction;

            try
            {
                transaction = product.StockOut(
                    command.Quantity,
                    command.ReferenceNumber,
                    command.Notes,
                    userId,
                    now);
            }
            catch (InsufficientStockException ex)
            {
                return Error.Validation(
                    "Product.InsufficientStock",
                    $"Insufficient stock. Requested: {ex.Requested}, Available: {ex.Available}.");
            }

            _context.InventoryTransactions.Add(transaction);

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException) when (attempt < 3)
            {
                continue;
            }

            AppMetrics.StockOut.Add(command.Quantity);
            return new StockOutResponse(
                transaction.Id,
                product.Id,
                transaction.ProductSku,
                transaction.ProductName,
                transaction.Quantity,
                transaction.StockBefore,
                transaction.StockAfter,
                transaction.TransactionDate);
        }
    }
}
