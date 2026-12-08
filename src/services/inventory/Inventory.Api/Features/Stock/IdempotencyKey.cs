using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Features.Stock;

public static class IdempotencyKey
{
    public const string Header = "Idempotency-Key";

    public static Guid Parse(string? value) =>
        Guid.TryParse(value, out var key) && key != Guid.Empty ? key : throw new IdempotencyKeyMissingException();

    public static async Task<StockChangeOutcome?> RepeatOfAsync(
        InventoryDbContext db, Guid key, Guid kindId, Guid productId, Guid warehouseId, long quantity, Guid? reasonId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var entry = await db.StockEntries.AsNoTracking().SingleOrDefaultAsync(e => e.IdempotencyKey == key, cancellationToken);
        if (entry is null)
        {
            return null;
        }

        if (!entry.Records(kindId, productId, warehouseId, quantity, reasonId))
        {
            throw StockErrors.IdempotencyKeyReusedError();
        }

        return new StockChangeOutcome(new StockChangeAnswer(entry.Id, entry.OnHandAfter), Repeated: true);
    }
}
