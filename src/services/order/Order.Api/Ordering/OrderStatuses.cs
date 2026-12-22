using BuildingBlocks.Lookups;

namespace Order.Api.Ordering;

public static class OrderStatuses
{
    public const string TypeCode = "order-status";
    public const string WaitingForStock = "waiting-for-stock";
    public const string Confirmed = "confirmed";
    public const string Rejected = "rejected";
    public const string Cancelled = "cancelled";

    public static readonly LookupValueDefinition WaitingForStockValue = new(Guid.Parse("babe8f37-b0df-4196-9d54-deaa8a4e515d"), WaitingForStock, "Waiting for stock");
    public static readonly LookupValueDefinition ConfirmedValue = new(Guid.Parse("5bc5cb21-a47b-4737-ae01-b9a263e7d6cf"), Confirmed, "Confirmed");
    public static readonly LookupValueDefinition RejectedValue = new(Guid.Parse("1c2a4605-f452-4114-b503-af0aea23d238"), Rejected, "Rejected");
    public static readonly LookupValueDefinition CancelledValue = new(Guid.Parse("75745e63-6301-46a9-bd3d-4d54106be02a"), Cancelled, "Cancelled");

    public static readonly LookupTypeDefinition Type = new(
        Guid.Parse("6c984e3a-8800-4a21-b43c-ae06401a7ec6"), TypeCode, "Order status", WaitingForStockValue, ConfirmedValue, RejectedValue, CancelledValue);

    public static LookupValueDefinition? Find(string? code) =>
        Type.Values.SingleOrDefault(v => string.Equals(v.Code, code, StringComparison.Ordinal));

    public static string CodeOf(Guid id) =>
        Type.Values.SingleOrDefault(v => v.Id == id)?.Code
        ?? throw new ArgumentException($"'{id}' is not an order status id.", nameof(id));
}
