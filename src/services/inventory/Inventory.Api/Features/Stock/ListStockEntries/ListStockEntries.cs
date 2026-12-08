using System.Text.Json.Serialization;
using BuildingBlocks.Validation;
using FluentValidation;

namespace Inventory.Api.Features.Stock.ListStockEntries;

public sealed record ListStockEntries(Guid ProductId, Guid WarehouseId, int Size = ListStockEntries.DefaultSize, string? After = null)
{
    public const int DefaultSize = 25;
    public const int MaxSize = 100;
}

public sealed record StockEntryItem(
    Guid Id,
    DateTimeOffset At,
    string Kind,
    long Quantity,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason,
    long OnHandAfter,
    string? UserEmail);

public sealed record StockEntryList(IReadOnlyList<StockEntryItem> Items, string? NextCursor);

public sealed class ListStockEntriesValidator : CommandValidator<ListStockEntries>
{
    public ListStockEntriesValidator()
    {
        RuleFor(x => x.Size).InclusiveBetween(1, ListStockEntries.MaxSize);
    }
}
