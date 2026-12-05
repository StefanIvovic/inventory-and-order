using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Settings.SetDefaultCurrency;

public static class SetDefaultCurrencyEndpoint
{
    [WolverinePut("/settings/default-currency")]
    public static async Task<IResult> SetDefault(SetDefaultCurrency command, IMessageBus bus, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(command, cancellationToken);
        return Results.NoContent();
    }
}
