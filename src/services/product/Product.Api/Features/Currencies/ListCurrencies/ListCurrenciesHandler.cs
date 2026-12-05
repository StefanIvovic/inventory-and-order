using BuildingBlocks.Core.Handlers;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Persistence;

namespace Product.Api.Features.Currencies.ListCurrencies;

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
