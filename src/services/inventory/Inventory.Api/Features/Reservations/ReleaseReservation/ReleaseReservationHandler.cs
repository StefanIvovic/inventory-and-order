using BuildingBlocks.Core.Handlers;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Inventory.Api.Features.Reservations.ReleaseReservation;

public sealed class ReleaseReservationHandler(IEventContext context, InventoryDbContext db) : MessageHandler<InventoryDbContext>(context, db)
{
    public async Task<OutgoingMessages> Handle(Contracts.ReleaseReservation message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var tenantId = ReservationTenant.Require(Tenant, message.TenantId, nameof(Contracts.ReleaseReservation));
        var now = Clock.GetUtcNow();
        var reservation = await Db.Reservations
            .FromSql($"""SELECT * FROM reservations WHERE "TenantId" = {tenantId} AND "OrderId" = {message.OrderId} FOR UPDATE""")
            .Include(r => r.Lines)
            .SingleOrDefaultAsync(cancellationToken);
        if (reservation is null)
        {
            Db.Reservations.Add(Reservation.ReleasedBeforeReserved(message.OrderId, now));
            return [];
        }

        if (!reservation.IsHeld)
        {
            return [];
        }

        var productIds = reservation.Lines.Select(line => line.ProductId).ToList();
        var stock = await ReservationLocks.LockAsync(Db, tenantId, productIds, cancellationToken);
        var skus = await ReservationLocks.SkusAsync(Db, productIds, cancellationToken);
        var outgoing = new OutgoingMessages();
        foreach (var line in reservation.Lines.OrderBy(line => line.ProductId))
        {
            var row = stock[line.ProductId];
            row.Release(line.Quantity);
            outgoing.Add(StockEvents.Availability(tenantId, skus[line.ProductId], row));
        }

        reservation.Release(now);
        return outgoing;
    }
}
