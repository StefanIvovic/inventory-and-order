using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Catalog;
using Product.Api.Persistence;

namespace Product.Api.Features.Currencies.AddCurrency;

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
