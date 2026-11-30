using BuildingBlocks.Validation;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Product.Api.Persistence;

namespace Product.Api.Features.Settings;

public sealed record GetSettings;

public sealed record SettingsResponse(string? DefaultCurrency, bool CanChange);

public sealed record SetDefaultCurrency(string Currency);

public sealed class SetDefaultCurrencyValidator : CommandValidator<SetDefaultCurrency>
{
    public SetDefaultCurrencyValidator(ProductDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        RuleFor(x => x.Currency)
            .NotEmpty()
            .MustAsync((code, cancellationToken) => db.TenantCurrencies.AnyAsync(c => c.Code == code, cancellationToken))
            .WithMessage("The currency is not in the tenant's list.");
    }
}
