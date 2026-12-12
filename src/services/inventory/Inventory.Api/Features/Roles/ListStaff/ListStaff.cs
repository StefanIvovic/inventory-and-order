using BuildingBlocks.Validation;
using FluentValidation;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;

namespace Inventory.Api.Features.Roles.ListStaff;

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
        RuleFor(x => x.Role).Must(role => role is null || InventoryRoles.Tenant.ContainsKey(role)).WithMessage("The role is not a tenant role.");
    }
}
