using BuildingBlocks.Core.Tenancy;

namespace Order.Api.Persistence;

public sealed class CartLine : ITenantOwned
{
    public const int MaxQuantity = 999;

    private CartLine()
    {
    }

    internal CartLine(Guid customerId, Guid productId, int quantity, DateTimeOffset addedAt)
    {
        CustomerId = customerId;
        ProductId = productId;
        Quantity = quantity;
        AddedAt = addedAt;
    }

    public string TenantId { get; private set; } = string.Empty;

    public Guid CustomerId { get; private set; }

    public Guid ProductId { get; private set; }

    public int Quantity { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }

    internal void SetQuantity(int quantity) => Quantity = quantity;
}
