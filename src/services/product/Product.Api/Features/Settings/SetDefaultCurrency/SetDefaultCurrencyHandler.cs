using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Persistence;

namespace Product.Api.Features.Settings.SetDefaultCurrency;

public sealed class SetDefaultCurrencyHandler(IRequestContext context, ProductDbContext db, ICommandValidation<SetDefaultCurrency> validation)
    : CommandHandler<ProductDbContext>(context, db)
{
    public async Task Handle(SetDefaultCurrency command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(ProductPermissions.SettingsManage, cancellationToken);
        await validation.EnsureValidAsync(command, cancellationToken);

        var settings = await Db.TenantSettings.SingleOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            Db.TenantSettings.Add(TenantSettings.Create(command.Currency));
            return;
        }

        settings.ChangeDefault(command.Currency);
    }
}
