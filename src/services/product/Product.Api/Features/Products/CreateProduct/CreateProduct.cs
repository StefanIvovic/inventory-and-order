using BuildingBlocks.Validation;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Product.Api.Persistence;

namespace Product.Api.Features.Products.CreateProduct;

public sealed record CreateProduct(string Sku, string Name, string? Description, decimal Price, string? Currency);

public sealed class CreateProductValidator : CommandValidator<CreateProduct>
{
    public CreateProductValidator(ProductDbContext db)
    {
        RuleFor(x => x.Sku).NotEmpty().Matches(ProductFieldRules.SkuPattern)
            .WithMessage("The SKU is 1 to 64 letters, digits, '.', '_' or '-'.");
        ProductFieldRules.Name(RuleFor(x => x.Name));
        ProductFieldRules.Description(RuleFor(x => x.Description));
        ProductFieldRules.Currency(RuleFor(x => x.Currency), db);
        ProductFieldRules.Price(RuleFor(x => x.Price), db, x => x.Currency);
    }
}
