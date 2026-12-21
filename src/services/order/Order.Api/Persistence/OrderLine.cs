using BuildingBlocks.Core.Tenancy;

namespace Order.Api.Persistence;

public sealed record OrderLineDraft(Guid ProductId, string Sku, string Name, decimal UnitPrice, int Quantity);

public sealed class OrderLine : ITenantOwned
{
    private OrderLine()
    {
    }

    internal OrderLine(Guid orderId, int lineNumber, OrderLineDraft draft)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(draft.Quantity);
        OrderId = orderId;
        LineNumber = lineNumber;
        ProductId = draft.ProductId;
        Sku = draft.Sku;
        Name = draft.Name;
        UnitPrice = draft.UnitPrice;
        Quantity = draft.Quantity;
        LineTotal = draft.UnitPrice * draft.Quantity;
    }

    public string TenantId { get; private set; } = string.Empty;

    public Guid OrderId { get; private set; }

    public int LineNumber { get; private set; }

    public Guid ProductId { get; private set; }

    public string Sku { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public decimal UnitPrice { get; private set; }

    public int Quantity { get; private set; }

    public decimal LineTotal { get; private set; }

    public long? ShortBy { get; private set; }

    internal void MarkShort(long shortBy) => ShortBy = shortBy;
}
