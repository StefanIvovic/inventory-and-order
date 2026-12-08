using BuildingBlocks.Core.Tenancy;

namespace Inventory.Api.Persistence;

public sealed class ProductStock : ITenantOwned
{
    private ProductStock()
    {
    }

    public string TenantId { get; private set; } = string.Empty;

    public Guid ProductId { get; private set; }

    public long OnHand { get; private set; }

    public long Version { get; private set; }

    public void Apply(long quantity)
    {
        OnHand = checked(OnHand + quantity);
        Version++;
    }
}
