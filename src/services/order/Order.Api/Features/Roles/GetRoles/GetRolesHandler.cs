using BuildingBlocks.Core.Handlers;
using Order.Api.Authorization;
using Order.Api.Persistence;

namespace Order.Api.Features.Roles.GetRoles;

public sealed class GetRolesHandler(IRequestContext context, OrderDbContext db) : CommandHandler<OrderDbContext>(context, db)
{
    public async Task<RolesResponse> Handle(GetRoles query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(OrderPermissions.RolesView, cancellationToken);

        var roles = OrderRoles.Tenant
            .Select(role => new RoleDto(
                role.Key,
                OrderRoles.DisplayNames[role.Key],
                [.. role.Value
                    .Select(permission => new PermissionDto(permission, OrderPermissions.DisplayNames[permission]))
                    .OrderBy(permission => permission.DisplayName, StringComparer.Ordinal)]))
            .OrderBy(role => role.DisplayName, StringComparer.Ordinal)
            .ToList();

        return new RolesResponse(roles, await Permissions.HasAsync(OrderPermissions.RolesAssign, cancellationToken));
    }
}
