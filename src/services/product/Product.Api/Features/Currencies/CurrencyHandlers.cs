using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Catalog;
using Product.Api.Persistence;

namespace Product.Api.Features.Currencies;

public sealed class ListCurrenciesHandler(IRequestContext context, ProductDbContext db) : CommandHandler<ProductDbContext>(context, db)
{
    public async Task<CurrencyList> Handle(ListCurrencies query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(ProductPermissions.ProductsView, cancellationToken);
        var canManage = await Permissions.HasAsync(ProductPermissions.SettingsManage, cancellationToken);

        var defaultCurrency = await Db.TenantSettings.Select(s => s.DefaultCurrency).SingleOrDefaultAsync(cancellationToken);
        var used = await Db.Products.Select(p => p.Currency).Distinct().ToListAsync(cancellationToken);
        var currencies = await Db.TenantCurrencies.AsNoTracking().OrderBy(c => c.Code).ToListAsync(cancellationToken);

        var items = currencies.Select(c =>
        {
            var isDefault = c.Code == defaultCurrency;
            return new CurrencyItem(
                c.Code,
                c.Name,
                c.MinorUnits,
                isDefault,
                new CurrencyActions(canManage && !isDefault && !used.Contains(c.Code), canManage && !isDefault));
        }).ToList();

        return new CurrencyList(items, new CurrencyListActions(canManage));
    }
}

public sealed class AddCurrencyHandler(IRequestContext context, ProductDbContext db, ICommandValidation<AddCurrency> validation)
    : CommandHandler<ProductDbContext>(context, db)
{
    public async Task Handle(AddCurrency command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(ProductPermissions.SettingsManage, cancellationToken);
        await validation.EnsureValidAsync(command, cancellationToken);

        if (await Db.TenantCurrencies.AnyAsync(c => c.Code == command.Code, cancellationToken))
        {
            throw CurrencyErrors.ExistsError();
        }

        Db.TenantCurrencies.Add(TenantCurrency.Create(command.Code, command.Name, (short)command.MinorUnits, Clock.GetUtcNow()));
    }
}

public sealed class RemoveCurrencyHandler(IRequestContext context, ProductDbContext db) : CommandHandler<ProductDbContext>(context, db)
{
    public async Task Handle(RemoveCurrency command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(ProductPermissions.SettingsManage, cancellationToken);

        var currency = await Db.TenantCurrencies.SingleOrDefaultAsync(c => c.Code == command.Code, cancellationToken)
            ?? throw CurrencyErrors.NotFound();

        if (await Db.TenantSettings.AnyAsync(s => s.DefaultCurrency == currency.Code, cancellationToken))
        {
            throw CurrencyErrors.IsDefaultError();
        }

        if (await Db.Products.AnyAsync(p => p.Currency == currency.Code, cancellationToken))
        {
            throw CurrencyErrors.InUseError();
        }

        Db.TenantCurrencies.Remove(currency);
    }
}
