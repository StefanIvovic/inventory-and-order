using BuildingBlocks.Core.Tenancy;

namespace Product.Api.Persistence;

public sealed class TenantSettings : ITenantOwned
{
    public const string InitialCurrency = "EUR";

    private TenantSettings()
    {
    }

    public string TenantId { get; private set; } = string.Empty;

    public string DefaultCurrency { get; private set; } = string.Empty;

    public static TenantSettings Create(string defaultCurrency)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultCurrency);
        return new TenantSettings { DefaultCurrency = defaultCurrency };
    }

    public bool ChangeDefault(string currency)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        if (DefaultCurrency == currency)
        {
            return false;
        }

        DefaultCurrency = currency;
        return true;
    }
}
