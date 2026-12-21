using BuildingBlocks.Validation;

namespace Order.Api.Features.Carts.SetCartLine;

public sealed record SetCartLineBody(decimal Quantity);

public sealed record SetCartLine(Guid ProductId, decimal Quantity);

public sealed class SetCartLineValidator : CommandValidator<SetCartLine>
{
    public SetCartLineValidator() => CartQuantity.Rule(RuleFor(x => x.Quantity));
}
