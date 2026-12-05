namespace Product.Api.Features.Catalog.GetCatalogProduct;

public sealed record GetCatalogProduct(Guid Id);

public sealed record CatalogDetail(Guid Id, string Sku, string Name, decimal Price, string Currency, string? Description);
