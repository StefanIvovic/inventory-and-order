using Microsoft.AspNetCore.Mvc;
using Wolverine;
using Wolverine.Http;

namespace Inventory.Api.Features.Stock.ReceiveStock;

public static class ReceiveStockEndpoint
{
    [WolverinePost("/stock/receipts")]
    public static async Task<IResult> Post(
        ReceiveStockBody body,
        [FromHeader(Name = IdempotencyKey.Header)] string? idempotencyKey,
        IMessageBus bus,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var outcome = await bus.InvokeAsync<StockChangeOutcome>(
            new ReceiveStock(idempotencyKey, body.ProductId, body.WarehouseId, body.Quantity), cancellationToken);
        return outcome.Repeated
            ? Results.Ok(outcome.Answer)
            : Results.Created($"/stock/{body.ProductId}/{body.WarehouseId}/entries", outcome.Answer);
    }
}
