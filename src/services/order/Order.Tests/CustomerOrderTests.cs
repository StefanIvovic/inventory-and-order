using Order.Api.Ordering;
using Order.Api.Persistence;

namespace Order.Tests;

public sealed class CustomerOrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Lamp = Guid.NewGuid();
    private static readonly Guid Desk = Guid.NewGuid();

    [Fact]
    public void PlacingNumbersTheLinesAndTotalsThem()
    {
        var order = Placed();

        Assert.Equal(OrderStatuses.WaitingForStockValue.Id, order.StatusId);
        Assert.Equal("C@ACME.TEST", order.NormalizedCustomerEmail);
        Assert.Equal(1001L, order.Number);
        Assert.Equal(62.5m, order.Total);
        Assert.Equal(4, order.Units);
        Assert.Equal(
            [$"1|{Lamp}|L-1|Lamp|12.5|3|37.5|", $"2|{Desk}|D-1|Desk|25|1|25|"],
            order.Lines.Select(l => $"{l.LineNumber}|{l.ProductId}|{l.Sku}|{l.Name}|{l.UnitPrice}|{l.Quantity}|{l.LineTotal}|{l.ShortBy}"));
    }

    [Fact]
    public void AnOrderNeedsALine()
    {
        Assert.Throws<ArgumentException>(() => CustomerOrder.Place(1001, Guid.NewGuid(), "c@acme.test", "EUR", Guid.NewGuid(), [], Now));
    }

    [Fact]
    public void AWaitingOrderIsConfirmedOnce()
    {
        var order = Placed();

        Assert.True(order.Confirm(Now.AddMinutes(1)));
        Assert.False(order.Confirm(Now.AddMinutes(2)));
        Assert.False(order.Reject([], Now.AddMinutes(3)));

        Assert.Equal(OrderStatuses.ConfirmedValue.Id, order.StatusId);
        Assert.Equal(Now.AddMinutes(1), order.ConfirmedAt);
        Assert.Null(order.RejectedAt);
    }

    [Fact]
    public void ARejectedOrderKeepsHowShortEachLineWas()
    {
        var order = Placed();

        Assert.True(order.Reject([(Desk, 1L)], Now.AddMinutes(1)));
        Assert.False(order.Confirm(Now.AddMinutes(2)));

        Assert.Equal(OrderStatuses.RejectedValue.Id, order.StatusId);
        Assert.Equal(Now.AddMinutes(1), order.RejectedAt);
        Assert.Equal(["", "1"], order.Lines.Select(l => $"{l.ShortBy}"));
    }

    [Fact]
    public void OnlyAConfirmedOrderIsCancelled()
    {
        var manager = Guid.NewGuid();
        var waiting = Placed();
        var rejected = Placed();
        rejected.Reject([], Now);
        var confirmed = Placed();
        confirmed.Confirm(Now);

        Assert.False(waiting.CanCancel);
        Assert.Equal(OrderErrors.OrderNotCancellable, Assert.Throws<OrderNotCancellableException>(() => waiting.Cancel(manager, Now)).Code);
        Assert.Throws<OrderNotCancellableException>(() => rejected.Cancel(manager, Now));
        Assert.True(confirmed.CanCancel);
        confirmed.Cancel(manager, Now.AddMinutes(5));
        Assert.Throws<OrderNotCancellableException>(() => confirmed.Cancel(manager, Now));

        Assert.Equal(OrderStatuses.CancelledValue.Id, confirmed.StatusId);
        Assert.Equal(Now.AddMinutes(5), confirmed.CancelledAt);
        Assert.Equal(manager, confirmed.CancelledBy);
    }

    private static CustomerOrder Placed() =>
        CustomerOrder.Place(
            1001,
            Guid.NewGuid(),
            " c@acme.test ",
            "EUR",
            Guid.NewGuid(),
            [new OrderLineDraft(Lamp, "L-1", "Lamp", 12.5m, 3), new OrderLineDraft(Desk, "D-1", "Desk", 25m, 1)],
            Now);
}
