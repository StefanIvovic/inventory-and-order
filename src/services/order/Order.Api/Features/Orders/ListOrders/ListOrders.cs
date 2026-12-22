using BuildingBlocks.Validation;
using FluentValidation;
using Order.Api.Ordering;
using Order.Api.Persistence;

namespace Order.Api.Features.Orders.ListOrders;

public sealed record ListOrders(string? Q = null, string? Status = null, int Size = ListOrders.DefaultSize, string? After = null, bool IncludeTotal = false)
{
    public const int DefaultSize = 25;
    public const int MaxSize = 100;
    public const string AllStatuses = "all";
}

public sealed record StaffOrderList(IReadOnlyList<StaffOrderItem> Items, string? NextCursor, int? Total);

public sealed record StaffOrderItem(
    Guid Id, long Number, DateTimeOffset PlacedAt, string CustomerEmail, string Status, int Units, decimal Total, string Currency, OrderActions Actions);

public sealed class ListOrdersValidator : CommandValidator<ListOrders>
{
    public ListOrdersValidator()
    {
        RuleFor(x => x.Size).InclusiveBetween(1, ListOrders.MaxSize);
        RuleFor(x => x.Q).MaximumLength(LocalUser.EmailMaxLength);
        RuleFor(x => x.Status)
            .Must(status => status is null or ListOrders.AllStatuses || OrderStatuses.Find(status) is not null)
            .WithMessage("The status is not an order status.");
    }
}
