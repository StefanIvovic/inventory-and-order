using BuildingBlocks.Validation;
using FluentValidation;
using Product.Api.Persistence;

namespace Product.Api.Features.Currencies.AddCurrency;

public sealed record AddCurrency(string Code, string Name, int MinorUnits);

public sealed class AddCurrencyValidator : CommandValidator<AddCurrency>
{
    public AddCurrencyValidator()
    {
        RuleFor(x => x.Code).NotEmpty().Matches("^[A-Z]{3}$").WithMessage("The code must be three upper-case letters.");
        RuleFor(x => x.Name).Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= TenantCurrency.NameMaxLength)
            .WithMessage($"The name is required and at most {TenantCurrency.NameMaxLength} characters.");
        RuleFor(x => x.MinorUnits).InclusiveBetween(0, TenantCurrency.MaxMinorUnits);
    }
}
