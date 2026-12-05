using BuildingBlocks.Validation;
using FluentValidation;
using Product.Api.Catalog;
using Product.Api.Persistence;

namespace Product.Api.Features.Products.ListProducts;

public sealed record ListProducts(string? Q = null, string Status = ListProducts.DefaultStatus, int Size = ListProducts.DefaultSize, string? After = null, bool IncludeTotal = false)
{
    public const int DefaultSize = 25;
    public const int MaxSize = 100;
    public const string DefaultStatus = ProductStatuses.Active;
    public const string AllStatuses = "all";
}

public sealed class ListProductsValidator : CommandValidator<ListProducts>
{
    public ListProductsValidator()
    {
        RuleFor(x => x.Size).InclusiveBetween(1, ListProducts.MaxSize);
        RuleFor(x => x.Q).MaximumLength(CatalogProduct.NameMaxLength);
        RuleFor(x => x.Status).Must(s => s is ProductStatuses.Active or ProductStatuses.Archived or ListProducts.AllStatuses)
            .WithMessage("The status is active, archived or all.");
    }
}
