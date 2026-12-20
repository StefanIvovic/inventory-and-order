namespace Inventory.Contracts;

public sealed record ReservationLine(Guid ProductId, long Quantity);
