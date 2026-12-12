using System.Text.Json.Serialization;

namespace Inventory.Api.Features.Roles;

public sealed record StaffRoleActions(bool CanAssignRoles);

public sealed record StaffMember(Guid Id, string? Email, IReadOnlyList<string> Roles, StaffRoleActions Actions);

public sealed record StaffList(
    IReadOnlyList<StaffMember> Items,
    string? NextCursor,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Total);

public sealed record UserRoles(Guid Id, string? Email, IReadOnlyList<string> Roles, StaffRoleActions Actions);
