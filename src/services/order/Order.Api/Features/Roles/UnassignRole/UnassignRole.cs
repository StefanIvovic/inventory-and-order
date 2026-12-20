using BuildingBlocks.Validation;
using FluentValidation;
using Order.Api.Authorization;

namespace Order.Api.Features.Roles.UnassignRole;

public sealed record UnassignRole(Guid UserId, string Role);

public sealed class UnassignRoleValidator : CommandValidator<UnassignRole>
{
    public UnassignRoleValidator() =>
        RuleFor(x => x.Role).Must(OrderRoles.Tenant.ContainsKey).WithMessage("The role is not a tenant role.");
}
