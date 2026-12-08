using Microsoft.AspNetCore.Mvc;
using Wolverine;
using Wolverine.Http;

namespace Inventory.Api.Features.Stock.AdjustStock;

public static class AdjustStockEndpoint
{
    [WolverinePost("/stock/adjustments")]
    public static async Task<IResult> Post(
        AdjustStockBody body,
        [FromHeader(Name = IdempotencyKey.Header)] string? idempotencyKey,
        IMessageBus bus,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var outcome = await bus.InvokeAsync<StockChangeOutcome>(
            new AdjustStock(idempotencyKey, body.ProductId, body.WarehouseId, body.Quantity, body.Reason), cancellationToken);
        return outcome.Repeated
            ? Results.Ok(outcome.Answer)
            : Results.Created($"/stock/{body.ProductId}/{body.WarehouseId}/entries", outcome.Answer);
    }
}
