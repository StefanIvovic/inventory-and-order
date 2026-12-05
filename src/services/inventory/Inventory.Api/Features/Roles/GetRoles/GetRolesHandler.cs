using BuildingBlocks.Core.Handlers;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;

namespace Inventory.Api.Features.Roles.GetRoles;

public sealed class GetRolesHandler(IRequestContext context, InventoryDbContext db) : CommandHandler<InventoryDbContext>(context, db)
{
    public async Task<RolesResponse> Handle(GetRoles query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(InventoryPermissions.RolesView, cancellationToken);

        var roles = InventoryRoles.Tenant
            .Select(role => new RoleDto(
                role.Key,
                InventoryRoles.DisplayNames[role.Key],
                [.. role.Value
                    .Select(permission => new PermissionDto(permission, InventoryPermissions.DisplayNames[permission]))
                    .OrderBy(permission => permission.DisplayName, StringComparer.Ordinal)]))
            .OrderBy(role => role.DisplayName, StringComparer.Ordinal)
            .ToList();

        return new RolesResponse(roles, await Permissions.HasAsync(InventoryPermissions.RolesAssign, cancellationToken));
    }
}
