using BuildingBlocks.Core.Handlers;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Inventory.Contracts;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Inventory.Api.Features.Reservations.ReserveStock;

public sealed class ReserveStockHandler(IEventContext context, InventoryDbContext db) : MessageHandler<InventoryDbContext>(context, db)
{
    public async Task<OutgoingMessages> Handle(Contracts.ReserveStock message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var tenantId = ReservationTenant.Require(Tenant, message.TenantId, nameof(Contracts.ReserveStock));
        var existing = await Db.Reservations.AsNoTracking().SingleOrDefaultAsync(r => r.OrderId == message.OrderId, cancellationToken);
        if (existing is not null)
        {
            return existing.IsHeld
                ? [new StockReserved(tenantId, message.OrderId)]
                : [new StockReservationRejected(tenantId, message.OrderId, [])];
        }

        var lines = Requested(message);
        var stock = await ReservationLocks.LockAsync(Db, tenantId, lines.Keys, cancellationToken);
        var shortages = lines
            .Select(line => (line.Key, Requested: line.Value, Available: stock.TryGetValue(line.Key, out var row) ? row.Available : 0))
            .Where(line => line.Requested > line.Available)
            .Select(line => new ReservationShortage(line.Key, line.Requested, line.Available))
            .ToList();
        if (shortages.Count > 0)
        {
            return [new StockReservationRejected(tenantId, message.OrderId, shortages)];
        }

        var skus = await ReservationLocks.SkusAsync(Db, lines.Keys, cancellationToken);
        var outgoing = new OutgoingMessages { new StockReserved(tenantId, message.OrderId) };
        foreach (var (productId, quantity) in lines.OrderBy(line => line.Key))
        {
            var row = stock[productId];
            row.Reserve(quantity);
            outgoing.Add(StockEvents.Availability(tenantId, skus[productId], row));
        }

        Db.Reservations.Add(Reservation.Held(message.OrderId, lines.Select(line => (line.Key, line.Value)), Clock.GetUtcNow()));
        return outgoing;
    }

    private static Dictionary<Guid, long> Requested(Contracts.ReserveStock message)
    {
        if (message.Lines is null || message.Lines.Count == 0 || message.Lines.Any(line => line.Quantity <= 0))
        {
            throw new InvalidOperationException($"{nameof(Contracts.ReserveStock)} for order '{message.OrderId}' needs at least one line, each with a positive quantity.");
        }

        return message.Lines.GroupBy(line => line.ProductId).ToDictionary(group => group.Key, group => group.Sum(line => line.Quantity));
    }
}
