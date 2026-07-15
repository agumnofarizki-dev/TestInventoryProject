using InventoryManagement.Application.Common;
using InventoryManagement.Application.Common.Observability;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Inventory.StockIn;

/// <summary>
/// Handles <see cref="StockInCommand"/>.
///
/// <para>
/// <strong>Steps:</strong>
/// <list type="number">
///   <item>Load the target product (soft-deleted products are excluded by the global query filter).</item>
///   <item>Delegate to <c>Product.StockIn()</c>, which updates CurrentStock and creates an InventoryTransaction.</item>
///   <item>Persist both the updated Product and the new InventoryTransaction with a single SaveChangesAsync call.</item>
/// </list>
/// </para>
/// </summary>
public sealed class StockInHandler : ICommandHandler<StockInCommand, StockInResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUser          _currentUser;
    private readonly IDateTime             _dateTime;

    public StockInHandler(
        IApplicationDbContext context,
        ICurrentUser          currentUser,
        IDateTime             dateTime)
    {
        _context     = context;
        _currentUser = currentUser;
        _dateTime    = dateTime;
    }

    public async Task<Result<StockInResponse>> Handle(
        StockInCommand    command,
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

            var transaction = product.StockIn(
                command.Quantity,
                command.SupplierId,
                command.ReferenceNumber,
                command.Notes,
                userId,
                now);

            _context.InventoryTransactions.Add(transaction);

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException) when (attempt < 3)
            {
                continue;
            }

            AppMetrics.StockIn.Add(command.Quantity);
            return new StockInResponse(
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
