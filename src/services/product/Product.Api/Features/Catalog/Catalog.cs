using System.Text.Json.Serialization;
using BuildingBlocks.Validation;
using FluentValidation;
using Product.Api.Persistence;

namespace Product.Api.Features.Catalog;

public sealed record ListCatalog(string? Q = null, int Size = ListCatalog.DefaultSize, string? After = null, bool IncludeTotal = false)
{
    public const int DefaultSize = 25;
    public const int MaxSize = 100;
}

public sealed record GetCatalogProduct(Guid Id);

public sealed record CatalogItem(Guid Id, string Sku, string Name, decimal Price, string Currency);

public sealed record CatalogList(
    IReadOnlyList<CatalogItem> Items,
    string? NextCursor,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Total);

public sealed record CatalogDetail(Guid Id, string Sku, string Name, decimal Price, string Currency, string? Description);

public sealed class ListCatalogValidator : CommandValidator<ListCatalog>
{
    public ListCatalogValidator()
    {
        RuleFor(x => x.Size).InclusiveBetween(1, ListCatalog.MaxSize);
        RuleFor(x => x.Q).MaximumLength(CatalogProduct.NameMaxLength);
    }
}
