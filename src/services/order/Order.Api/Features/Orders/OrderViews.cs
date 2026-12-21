using System.Text.Json.Serialization;
using Order.Api.Ordering;
using Order.Api.Persistence;

namespace Order.Api.Features.Orders;

public sealed record OrderView(
    Guid Id,
    long Number,
    DateTimeOffset PlacedAt,
    string Status,
    string Currency,
    decimal Total,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? CustomerEmail,
    IReadOnlyList<OrderLineView> Lines,
    OrderActions Actions)
{
    public static OrderView ForCustomer(CustomerOrder order) => Of(order, null, canCancel: false);

    public static OrderView Of(CustomerOrder order, string? customerEmail, bool canCancel)
    {
        ArgumentNullException.ThrowIfNull(order);
        return new OrderView(
            order.Id,
            order.Number,
            order.PlacedAt,
            OrderStatuses.CodeOf(order.StatusId),
            order.Currency,
            order.Total,
            customerEmail,
            [.. order.Lines.OrderBy(l => l.LineNumber).Select(l => new OrderLineView(l.LineNumber, l.ProductId, l.Sku, l.Name, l.UnitPrice, l.Quantity, l.LineTotal, l.ShortBy))],
            new OrderActions(canCancel));
    }
}

public sealed record OrderLineView(int LineNumber, Guid ProductId, string Sku, string Name, decimal UnitPrice, int Quantity, decimal LineTotal, long? ShortBy);

public sealed record OrderActions(bool CanCancel);
