namespace Product.Api.Persistence;

public sealed class DefaultCurrency
{
    private DefaultCurrency()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public short MinorUnits { get; private set; }
}
