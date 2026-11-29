using BuildingBlocks.Core.Errors;

namespace Product.Api.Users;

public static class UserErrors
{
    public static NotFoundException NotFound() => new("user");

    public static DomainException UserDisabled() =>
        new("user-disabled", DomainErrorKind.Conflict, "The user is disabled.");

    public static DomainException CannotRemoveOwnAdministrator() =>
        new("cannot-remove-own-admin", DomainErrorKind.Conflict, "You cannot remove the Administrator role from yourself.");
}
