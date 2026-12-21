using BuildingBlocks.Core.Tenancy;
using Inventory.Api.Stock;

namespace Inventory.Api.Persistence;

public sealed class Reservation : ITenantOwned
{
    private readonly List<ReservationLine> lines = [];

    private Reservation()
    {
    }

    public string TenantId { get; private set; } = string.Empty;

    public Guid OrderId { get; private set; }

    public Guid StatusId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ReleasedAt { get; private set; }

    public IReadOnlyList<ReservationLine> Lines => lines;

    public bool IsHeld => StatusId == ReservationStatuses.HeldValue.Id;

    public static Reservation Held(Guid orderId, IEnumerable<(Guid ProductId, long Quantity)> lines, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var reservation = new Reservation { OrderId = orderId, StatusId = ReservationStatuses.HeldValue.Id, CreatedAt = now };
        reservation.lines.AddRange(lines.Select(line => new ReservationLine(orderId, line.ProductId, line.Quantity)));
        return reservation;
    }

    public static Reservation ReleasedBeforeReserved(Guid orderId, DateTimeOffset now) =>
        new() { OrderId = orderId, StatusId = ReservationStatuses.ReleasedValue.Id, CreatedAt = now, ReleasedAt = now };

    public void Release(DateTimeOffset now)
    {
        StatusId = ReservationStatuses.ReleasedValue.Id;
        ReleasedAt = now;
    }
}
