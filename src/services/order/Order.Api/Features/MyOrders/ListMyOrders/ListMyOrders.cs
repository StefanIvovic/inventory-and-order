using BuildingBlocks.Validation;
using FluentValidation;

namespace Order.Api.Features.MyOrders.ListMyOrders;

public sealed record ListMyOrders(int Size = ListMyOrders.DefaultSize, string? After = null, bool IncludeTotal = false)
{
    public const int DefaultSize = 25;
    public const int MaxSize = 100;
}

public sealed record MyOrderList(IReadOnlyList<MyOrderItem> Items, string? NextCursor, int? Total);

public sealed record MyOrderItem(Guid Id, long Number, DateTimeOffset PlacedAt, string Status, int Units, decimal Total, string Currency);

public sealed class ListMyOrdersValidator : CommandValidator<ListMyOrders>
{
    public ListMyOrdersValidator() => RuleFor(x => x.Size).InclusiveBetween(1, ListMyOrders.MaxSize);
}
