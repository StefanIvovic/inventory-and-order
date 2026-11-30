using BuildingBlocks.Core.Tenancy;

namespace Product.Api.Persistence;

public sealed class TenantCurrency : ITenantOwned
{
    public const int CodeLength = 3;
    public const int NameMaxLength = 100;
    public const short MaxMinorUnits = 4;

    private TenantCurrency()
    {
    }

    public string TenantId { get; private set; } = string.Empty;

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public short MinorUnits { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static TenantCurrency Create(string code, string name, short minorUnits, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new TenantCurrency { Code = code, Name = name.Trim(), MinorUnits = minorUnits, CreatedAt = now };
    }

    public bool Allows(decimal amount) => DecimalPlaces(amount) <= MinorUnits;

    public static decimal Trim(decimal amount) => amount / 1.0000000000000000000000000000m;

    public static int DecimalPlaces(decimal amount)
    {
        var bits = decimal.GetBits(Trim(amount));
        return (bits[3] >> 16) & 0xFF;
    }
}
