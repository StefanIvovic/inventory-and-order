using BuildingBlocks.Validation;
using FluentValidation;
using Inventory.Api.Persistence;

namespace Inventory.Api.Features.ProductCopies.SearchProducts;

public sealed record SearchProducts(string? Q = null, int Size = SearchProducts.DefaultSize, string? After = null)
{
    public const int DefaultSize = 10;
    public const int MaxSize = 100;
}

public sealed class SearchProductsValidator : CommandValidator<SearchProducts>
{
    public SearchProductsValidator()
    {
        RuleFor(x => x.Size).InclusiveBetween(1, SearchProducts.MaxSize);
        RuleFor(x => x.Q).MaximumLength(ProductCopy.NameMaxLength);
    }
}
