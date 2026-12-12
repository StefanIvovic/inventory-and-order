using System.Text.Json.Serialization;
using BuildingBlocks.Validation;
using FluentValidation;
using Inventory.Api.Stock;

namespace Inventory.Api.Features.Stock.ListStockEntries;

public sealed record ListStockEntries(
    Guid ProductId,
    Guid WarehouseId,
    string? Q = null,
    string? Kind = null,
    string? Reason = null,
    int Size = ListStockEntries.DefaultSize,
    string? After = null,
    bool IncludeTotal = false)
{
    public const int DefaultSize = 25;
    public const int MaxSize = 100;
    public const int MaxSearchLength = 256;
}

public sealed record StockEntryItem(
    Guid Id,
    DateTimeOffset At,
    string Kind,
    long Quantity,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason,
    long OnHandAfter,
    string? UserEmail);

public sealed record StockEntryList(
    IReadOnlyList<StockEntryItem> Items,
    string? NextCursor,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Total);

public sealed class ListStockEntriesValidator : CommandValidator<ListStockEntries>
{
    public ListStockEntriesValidator()
    {
        RuleFor(x => x.Size).InclusiveBetween(1, ListStockEntries.MaxSize);
        RuleFor(x => x.Q).MaximumLength(ListStockEntries.MaxSearchLength);
        RuleFor(x => x.Kind)
            .Must(kind => kind is null || StockEntryKinds.Type.Values.Any(v => string.Equals(v.Code, kind, StringComparison.Ordinal)))
            .WithMessage("The kind must be a stock-entry-kind code.");
        RuleFor(x => x.Reason)
            .Must(reason => reason is null || AdjustmentReasons.Find(reason) is not null)
            .WithMessage("The reason must be an adjustment-reason code.");
    }
}
