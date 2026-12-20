using BuildingBlocks.Validation;
using FluentValidation;
using Order.Api.Authorization;
using Order.Api.Persistence;

namespace Order.Api.Features.Roles.ListStaff;

public sealed record ListStaff(string? Q = null, string? Role = null, int Size = ListStaff.DefaultSize, string? After = null, bool IncludeTotal = false)
{
    public const int DefaultSize = 25;
    public const int MaxSize = 100;
}

public sealed class ListStaffValidator : CommandValidator<ListStaff>
{
    public ListStaffValidator()
    {
        RuleFor(x => x.Size).InclusiveBetween(1, ListStaff.MaxSize);
        RuleFor(x => x.Q).MaximumLength(LocalUser.EmailMaxLength);
        RuleFor(x => x.Role).Must(role => role is null || OrderRoles.Tenant.ContainsKey(role)).WithMessage("The role is not a tenant role.");
    }
}
