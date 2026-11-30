using BuildingBlocks.Core.Errors;

namespace Product.Api.Catalog;

public static class CurrencyErrors
{
    public const string Exists = "currency-exists";
    public const string InUse = "currency-in-use";
    public const string IsDefault = "currency-is-default";
    public const string Unavailable = "currency-unavailable";

    public static NotFoundException NotFound() => new("currency");

    public static DomainException ExistsError() =>
        new(Exists, DomainErrorKind.Conflict, "The tenant already has this currency.");

    public static DomainException InUseError() =>
        new(InUse, DomainErrorKind.Conflict, "The currency is used by at least one product.");

    public static DomainException IsDefaultError() =>
        new(IsDefault, DomainErrorKind.Conflict, "The tenant's default currency cannot be removed.");

    public static DomainException UnavailableError() =>
        new(Unavailable, DomainErrorKind.Conflict, "The currency is no longer in the tenant's list.");
}
