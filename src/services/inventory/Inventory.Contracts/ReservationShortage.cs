namespace Inventory.Contracts;

public sealed record ReservationShortage(Guid ProductId, long Requested, long Available);
