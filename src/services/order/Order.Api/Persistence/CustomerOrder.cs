using BuildingBlocks.Core.Tenancy;
using Order.Api.Ordering;

namespace Order.Api.Persistence;

public sealed class CustomerOrder : ITenantOwned
{
    private readonly List<OrderLine> lines = [];

    private CustomerOrder()
    {
    }

    public string TenantId { get; private set; } = string.Empty;

    public Guid Id { get; private set; }

    public long Number { get; private set; }

    public Guid CustomerId { get; private set; }

    public string CustomerEmail { get; private set; } = string.Empty;

    public string NormalizedCustomerEmail { get; private set; } = string.Empty;

    public Guid StatusId { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public decimal Total { get; private set; }

    public Guid IdempotencyKey { get; private set; }

    public DateTimeOffset PlacedAt { get; private set; }

    public DateTimeOffset? ConfirmedAt { get; private set; }

    public DateTimeOffset? RejectedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public Guid? CancelledBy { get; private set; }

    public IReadOnlyList<OrderLine> Lines => lines;

    public int Units => lines.Sum(l => l.Quantity);

    public bool CanCancel => StatusId == OrderStatuses.ConfirmedValue.Id;

    public static CustomerOrder Place(
        long number,
        Guid customerId,
        string customerEmail,
        string currency,
        Guid idempotencyKey,
        IReadOnlyList<OrderLineDraft> drafts,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentException.ThrowIfNullOrWhiteSpace(customerEmail);
        if (drafts.Count == 0)
        {
            throw new ArgumentException("An order needs at least one line.", nameof(drafts));
        }

        var order = new CustomerOrder
        {
            Id = Guid.CreateVersion7(),
            Number = number,
            CustomerId = customerId,
            CustomerEmail = customerEmail.Trim(),
            NormalizedCustomerEmail = LocalUser.Normalize(customerEmail),
            StatusId = OrderStatuses.WaitingForStockValue.Id,
            Currency = currency,
            IdempotencyKey = idempotencyKey,
            PlacedAt = now,
        };
        order.lines.AddRange(drafts.Select((draft, index) => new OrderLine(order.Id, index + 1, draft)));
        order.Total = order.lines.Sum(l => l.LineTotal);
        return order;
    }

    public bool Confirm(DateTimeOffset now)
    {
        if (!IsWaiting)
        {
            return false;
        }

        StatusId = OrderStatuses.ConfirmedValue.Id;
        ConfirmedAt = now;
        return true;
    }

    public bool Reject(IEnumerable<(Guid ProductId, long ShortBy)> shortages, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(shortages);
        if (!IsWaiting)
        {
            return false;
        }

        foreach (var (productId, shortBy) in shortages)
        {
            foreach (var line in lines.Where(l => l.ProductId == productId))
            {
                line.MarkShort(shortBy);
            }
        }

        StatusId = OrderStatuses.RejectedValue.Id;
        RejectedAt = now;
        return true;
    }

    public void Cancel(Guid cancelledBy, DateTimeOffset now)
    {
        if (!CanCancel)
        {
            throw new OrderNotCancellableException();
        }

        StatusId = OrderStatuses.CancelledValue.Id;
        CancelledAt = now;
        CancelledBy = cancelledBy;
    }

    private bool IsWaiting => StatusId == OrderStatuses.WaitingForStockValue.Id;
}
