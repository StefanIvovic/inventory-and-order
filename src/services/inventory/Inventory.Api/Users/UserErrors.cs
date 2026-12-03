using BuildingBlocks.Core.Errors;

namespace Inventory.Api.Users;

public static class UserErrors
{
    public static NotFoundException NotFound() => new("user");

    public static DomainException UserDisabled() =>
        new("user-disabled", DomainErrorKind.Conflict, "The user is disabled.");

    public static DomainException CannotRemoveOwnManager() =>
        new("cannot-remove-own-manager", DomainErrorKind.Conflict, "You cannot remove the Manager role from yourself.");
}
