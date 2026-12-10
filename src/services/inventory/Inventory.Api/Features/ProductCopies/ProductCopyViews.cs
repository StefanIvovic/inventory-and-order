namespace Inventory.Api.Features.ProductCopies;

public sealed record ProductMatch(Guid Id, string Sku, string Name);

public sealed record ProductMatchList(IReadOnlyList<ProductMatch> Items, string? NextCursor);
