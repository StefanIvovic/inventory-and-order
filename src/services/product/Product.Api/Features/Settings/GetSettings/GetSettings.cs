namespace Product.Api.Features.Settings.GetSettings;

public sealed record GetSettings;

public sealed record SettingsResponse(string? DefaultCurrency, bool CanChange);
