using BuildingBlocks.Lookups;

namespace Inventory.Api.Stock;

public static class StockEntryKinds
{
    public const string TypeCode = "stock-entry-kind";
    public const string Received = "received";
    public const string Adjusted = "adjusted";

    public static readonly LookupValueDefinition ReceivedValue = new(Guid.Parse("7a2c9e54-1f6b-4d83-b0e7-5c4a8f1d2b96"), Received, "Received");
    public static readonly LookupValueDefinition AdjustedValue = new(Guid.Parse("f04b6d28-93a1-4c5e-a7f2-8e1c3b9d5a60"), Adjusted, "Adjusted");

    public static readonly LookupTypeDefinition Type = new(
        Guid.Parse("e1b47d2c-6a85-4f93-8c0e-3d9a5f1b7e62"), TypeCode, "Stock entry kind", ReceivedValue, AdjustedValue);
}
