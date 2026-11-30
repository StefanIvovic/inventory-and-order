using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Product.Api.Persistence;

namespace Product.Api.Features.Products;

public static class ProductFieldRules
{
    public const string SkuPattern = "^[A-Za-z0-9._-]{1,64}$";

    public static void Name<T>(IRuleBuilderInitial<T, string> rule) =>
        rule.Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= CatalogProduct.NameMaxLength)
            .WithMessage($"The name is required and at most {CatalogProduct.NameMaxLength} characters.");

    public static void Description<T>(IRuleBuilderInitial<T, string?> rule) =>
        rule.Must(description => description is null || description.Trim().Length <= CatalogProduct.DescriptionMaxLength)
            .WithMessage($"The description is at most {CatalogProduct.DescriptionMaxLength} characters.");

    public static void Price<T>(IRuleBuilderInitial<T, decimal> rule, ProductDbContext db, Func<T, string?> currencyOf)
    {
        rule.InclusiveBetween(0m, CatalogProduct.MaxPrice)
            .MustAsync(async (command, price, cancellationToken) =>
            {
                var code = currencyOf(command) ?? await DefaultCurrencyAsync(db, cancellationToken);
                var currency = await db.TenantCurrencies.AsNoTracking().SingleOrDefaultAsync(c => c.Code == code, cancellationToken);
                return currency is null || currency.Allows(price);
            })
            .WithMessage("The price has more decimal places than its currency allows.");
    }

    public static void Currency<T>(IRuleBuilderInitial<T, string?> rule, ProductDbContext db) =>
        rule.MustAsync(async (code, cancellationToken) => code is null || await db.TenantCurrencies.AnyAsync(c => c.Code == code, cancellationToken))
            .WithMessage("The currency is not in the tenant's list.");

    public static Task<string?> DefaultCurrencyAsync(ProductDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return db.TenantSettings.Select(s => (string?)s.DefaultCurrency).SingleOrDefaultAsync(cancellationToken);
    }
}
