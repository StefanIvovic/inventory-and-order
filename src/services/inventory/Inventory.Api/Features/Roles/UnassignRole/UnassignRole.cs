using BuildingBlocks.Validation;
using FluentValidation;
using Inventory.Api.Authorization;

namespace Inventory.Api.Features.Roles.UnassignRole;

public sealed record UnassignRole(Guid UserId, string Role);

public sealed class UnassignRoleValidator : CommandValidator<UnassignRole>
{
    public UnassignRoleValidator() =>
        RuleFor(x => x.Role).Must(InventoryRoles.Tenant.ContainsKey).WithMessage("The role is not a tenant role.");
}
