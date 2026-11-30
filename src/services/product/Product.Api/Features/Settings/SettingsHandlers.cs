using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Persistence;
using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Settings;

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

public static class SettingsEndpoints
{
    [WolverineGet("/settings")]
    public static Task<SettingsResponse> Get(IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<SettingsResponse>(new GetSettings(), cancellationToken);

    [WolverinePut("/settings/default-currency")]
    public static async Task<IResult> SetDefault(SetDefaultCurrency command, IMessageBus bus, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(command, cancellationToken);
        return Results.NoContent();
    }
}
