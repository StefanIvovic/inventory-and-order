using BuildingBlocks.Validation;
using FluentValidation;
using Identity.Api.Authorization;

namespace Identity.Api.Features.Roles.ListStaff;

public sealed record ListStaff(string? Q = null, string? Role = null, int Size = ListStaff.DefaultSize, string? After = null, bool IncludeTotal = false)
{
    public const int DefaultSize = 25;
    public const int MaxSize = 100;
    public const int MaxSearchLength = 256;
}

public sealed class ListStaffValidator : CommandValidator<ListStaff>
{
    public ListStaffValidator()
    {
        RuleFor(x => x.Size).InclusiveBetween(1, ListStaff.MaxSize);
        RuleFor(x => x.Q).MaximumLength(ListStaff.MaxSearchLength);
        RuleFor(x => x.Role)
            .Must(role => role is null || IdentityRoles.Tenant.ContainsKey(role))
            .WithMessage("The role must be a tenant role.");
    }
}
