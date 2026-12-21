using BuildingBlocks.Lookups;

namespace Inventory.Api.Stock;

public static class ReservationStatuses
{
    public const string TypeCode = "reservation-status";
    public const string Held = "held";
    public const string Released = "released";

    public static readonly LookupValueDefinition HeldValue = new(Guid.Parse("30a60df2-a781-44f5-89fd-6136f0e9adba"), Held, "Held");
    public static readonly LookupValueDefinition ReleasedValue = new(Guid.Parse("09ee768a-ad61-4693-959f-4c5cb58487f7"), Released, "Released");

    public static readonly LookupTypeDefinition Type = new(
        Guid.Parse("46ce81a8-356a-4a00-af54-fd2c66ed1654"), TypeCode, "Reservation status", HeldValue, ReleasedValue);
}
