using BuildingBlocks.Validation;
using FluentValidation;
using Product.Api.Persistence;

namespace Product.Api.Features.Products.UpdateProduct;

public sealed record UpdateProductBody(string Name, string? Description, decimal Price, string Currency, string? Sku);

public sealed record UpdateProduct(Guid Id, string Name, string? Description, decimal Price, string Currency, string? Sku);

public sealed class UpdateProductValidator : CommandValidator<UpdateProduct>
{
    public UpdateProductValidator(ProductDbContext db)
    {
        ProductFieldRules.Name(RuleFor(x => x.Name));
        ProductFieldRules.Description(RuleFor(x => x.Description));
        RuleFor(x => x.Currency).NotEmpty();
        ProductFieldRules.Currency(RuleFor(x => (string?)x.Currency), db);
        ProductFieldRules.Price(RuleFor(x => x.Price), db, x => x.Currency);
    }
}
