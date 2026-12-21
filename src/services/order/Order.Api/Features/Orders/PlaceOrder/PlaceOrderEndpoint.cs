using Microsoft.AspNetCore.Mvc;
using Wolverine;
using Wolverine.Http;

namespace Order.Api.Features.Orders.PlaceOrder;

public static class PlaceOrderEndpoint
{
    [WolverinePost("/orders")]
    public static async Task<IResult> Post(
        [FromHeader(Name = IdempotencyKey.Header)] string? idempotencyKey,
        IMessageBus bus,
        CancellationToken cancellationToken)
    {
        var placement = await bus.InvokeAsync<OrderPlacement>(new PlaceOrder(idempotencyKey), cancellationToken);
        return placement.Repeated
            ? Results.Ok(placement.Order)
            : Results.Created($"/my/orders/{placement.Order.Id}", placement.Order);
    }
}
