using BuildingBlocks.Core.Tenancy;

namespace Order.Api.Persistence;

public sealed class OrderNumber : ITenantOwned
{
    private OrderNumber()
    {
    }

    public string TenantId { get; private set; } = string.Empty;

    public long Next { get; private set; }
}
