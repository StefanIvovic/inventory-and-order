using BuildingBlocks.Core.Tenancy;
using Inventory.Api.Stock;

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

    public bool IsActive => StatusId == WarehouseStatuses.ActiveValue.Id;

    public string Status => WarehouseStatuses.CodeOf(StatusId);

    public static string Normalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.Trim().ToUpperInvariant();
    }

    public static Warehouse Create(string code, string name, string address, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(address);
        return new Warehouse
        {
            Id = Guid.CreateVersion7(),
            Code = code,
            NormalizedCode = Normalize(code),
            Name = name.Trim(),
            NormalizedName = Normalize(name),
            Address = address.Trim(),
            StatusId = WarehouseStatuses.ActiveValue.Id,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public void Deactivate(bool holdsStock, DateTimeOffset now)
    {
        if (!IsActive)
        {
            return;
        }

        if (holdsStock)
        {
            throw WarehouseErrors.HasStockError();
        }

        StatusId = WarehouseStatuses.InactiveValue.Id;
        UpdatedAt = now;
    }

    public void Change(string name, string address, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(address);
        var cleanName = name.Trim();
        var cleanAddress = address.Trim();
        if (Name == cleanName && Address == cleanAddress)
        {
            return;
        }

        Name = cleanName;
        NormalizedName = Normalize(cleanName);
        Address = cleanAddress;
        UpdatedAt = now;
    }
}
