using BuildingBlocks.Core.Handlers;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Persistence;

namespace Product.Api.Features.Settings.GetSettings;

public sealed class GetSettingsHandler(IRequestContext context, ProductDbContext db) : CommandHandler<ProductDbContext>(context, db)
{
    public async Task<SettingsResponse> Handle(GetSettings query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(ProductPermissions.ProductsView, cancellationToken);
        var currency = await Db.TenantSettings.Select(s => s.DefaultCurrency).SingleOrDefaultAsync(cancellationToken);
        return new SettingsResponse(currency, await Permissions.HasAsync(ProductPermissions.SettingsManage, cancellationToken));
    }
}
