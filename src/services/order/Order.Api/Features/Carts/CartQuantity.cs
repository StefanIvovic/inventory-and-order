using FluentValidation;
using FluentValidation.Results;
using Order.Api.Persistence;

namespace Order.Api.Features.Carts;

public static class CartQuantity
{
    public const string Message = "The quantity must be a whole number from 1 to 999.";

    public static void Rule<T>(IRuleBuilderInitial<T, decimal> rule) =>
        rule.Must(quantity => quantity >= 1 && quantity <= CartLine.MaxQuantity && decimal.Truncate(quantity) == quantity)
            .WithMessage(Message);

    public static ValidationException TooMany(string property) =>
        new([new ValidationFailure(property, $"A line holds at most {CartLine.MaxQuantity} units.")]);
}
