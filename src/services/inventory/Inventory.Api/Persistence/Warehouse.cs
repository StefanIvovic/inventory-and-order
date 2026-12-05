using BuildingBlocks.Core.Tenancy;

namespace Inventory.Api.Persistence;

public sealed class Warehouse : ITenantOwned
{
    public const int CodeMaxLength = 32;
    public const int NameMaxLength = 200;
    public const int AddressMaxLength = 500;

    private Warehouse()
    {
    }

    public Guid Id { get; private set; }

    public string TenantId { get; private set; } = string.Empty;

    public string Code { get; private set; } = string.Empty;

    public string NormalizedCode { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public string Address { get; private set; } = string.Empty;

    public Guid StatusId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }
}
