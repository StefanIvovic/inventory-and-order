using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Settings.GetSettings;

public static class GetSettingsEndpoint
{
    [WolverineGet("/settings")]
    public static Task<SettingsResponse> Get(IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<SettingsResponse>(new GetSettings(), cancellationToken);
}
