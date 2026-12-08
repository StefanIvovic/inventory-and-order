using BuildingBlocks.Lookups;

namespace Inventory.Api.Stock;

public static class AdjustmentReasons
{
    public const string TypeCode = "adjustment-reason";
    public const string Damaged = "damaged";
    public const string Lost = "lost";
    public const string CountCorrection = "count-correction";
    public const string Other = "other";

    public static readonly LookupValueDefinition DamagedValue = new(Guid.Parse("3b8d1f6a-c2e4-4970-8d5b-a6f0e9c1b273"), Damaged, "Damaged");
    public static readonly LookupValueDefinition LostValue = new(Guid.Parse("d95e2c07-7b4a-4f18-b3c6-2e8a1d4f9b05"), Lost, "Lost");
    public static readonly LookupValueDefinition CountCorrectionValue = new(Guid.Parse("61a4f8b3-5e0d-4c29-9f7a-c3b2e6d8a014"), CountCorrection, "Count correction");
    public static readonly LookupValueDefinition OtherValue = new(Guid.Parse("a8c3e5d1-0f72-4b96-8e4a-1d7b5c2f6e39"), Other, "Other");

    public static readonly LookupTypeDefinition Type = new(
        Guid.Parse("5c8e2a71-9d3f-4b06-a1e4-7f2b6c9d0e38"), TypeCode, "Adjustment reason", DamagedValue, LostValue, CountCorrectionValue, OtherValue);

    public static LookupValueDefinition? Find(string? code) =>
        Type.Values.SingleOrDefault(v => string.Equals(v.Code, code, StringComparison.Ordinal));
}
