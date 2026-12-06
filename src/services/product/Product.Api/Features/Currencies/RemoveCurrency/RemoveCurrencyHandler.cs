using BuildingBlocks.Core.Handlers;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Catalog;
using Product.Api.Persistence;

namespace Product.Api.Features.Currencies.RemoveCurrency;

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
