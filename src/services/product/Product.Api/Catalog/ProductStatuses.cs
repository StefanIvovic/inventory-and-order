using BuildingBlocks.Lookups;

namespace Product.Api.Catalog;

public static class ProductStatuses
{
    public const string TypeCode = "product-status";
    public const string Active = "active";
    public const string Archived = "archived";

    public static readonly LookupValueDefinition ActiveValue = new(Guid.Parse("6a1d2f4e-3b7c-4e1a-9f58-2c0d7b3e8a41"), Active, "Active");
    public static readonly LookupValueDefinition ArchivedValue = new(Guid.Parse("b84e9c13-5d2a-4f6b-8e07-91c3a6d2f5b8"), Archived, "Archived");

    public static readonly LookupTypeDefinition Type = new(
        Guid.Parse("d3f7a2c9-1e48-4b6d-a5c0-7e9b2f418d63"), TypeCode, "Product status", ActiveValue, ArchivedValue);

    public static string CodeOf(Guid id) =>
        Type.Values.SingleOrDefault(v => v.Id == id)?.Code
        ?? throw new ArgumentException($"'{id}' is not a product status id.", nameof(id));
}
