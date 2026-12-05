using BuildingBlocks.Validation;
using FluentValidation;
using Product.Api.Authorization;

namespace Product.Api.Features.Roles.AssignRole;

public sealed record AssignRole(Guid UserId, string Role);

public sealed class AssignRoleValidator : CommandValidator<AssignRole>
{
    public AssignRoleValidator() =>
        RuleFor(x => x.Role).Must(ProductRoles.Tenant.ContainsKey).WithMessage("The role is not a tenant role.");
}
