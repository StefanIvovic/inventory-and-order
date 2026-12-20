using BuildingBlocks.Validation;
using FluentValidation;
using Order.Api.Authorization;

namespace Order.Api.Features.Roles.AssignRole;

public sealed record AssignRole(Guid UserId, string Role);

public sealed class AssignRoleValidator : CommandValidator<AssignRole>
{
    public AssignRoleValidator() =>
        RuleFor(x => x.Role).Must(OrderRoles.Tenant.ContainsKey).WithMessage("The role is not a tenant role.");
}
