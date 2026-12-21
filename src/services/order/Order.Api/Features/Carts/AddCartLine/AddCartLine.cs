using BuildingBlocks.Validation;
using FluentValidation;

namespace Order.Api.Features.Carts.AddCartLine;

public sealed record AddCartLineBody(Guid ProductId, decimal Quantity);

public sealed record AddCartLine(Guid ProductId, decimal Quantity);

public sealed class AddCartLineValidator : CommandValidator<AddCartLine>
{
    public AddCartLineValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        CartQuantity.Rule(RuleFor(x => x.Quantity));
    }
}
