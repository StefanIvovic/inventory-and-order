using System.Text.Json;
using Inventory.Api.Persistence;

namespace Inventory.Tests;

public static class StaffRolesApi
{
    public static async Task<Guid> PersonAsync(
        InventoryApp app,
        string? email,
        IReadOnlyList<string>? roles = null,
        string? userType = LocalUser.Staff,
        bool disabled = false,
        string tenant = WarehouseApi.Tenant,
        Guid? id = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        var user = id ?? Guid.NewGuid();
        await app.ExecuteAsync(
            "INSERT INTO local_users (\"TenantId\", \"UserId\", \"UserType\", \"Email\", \"NormalizedEmail\", \"IsDisabled\") VALUES (@tenant, @user, @type, @email, @normalized, @disabled)",
            ("tenant", tenant),
            ("user", user),
            ("type", (object?)userType ?? DBNull.Value),
            ("email", (object?)email ?? DBNull.Value),
            ("normalized", (object?)(email is null ? null : LocalUser.Normalize(email)) ?? DBNull.Value),
            ("disabled", disabled));
        foreach (var role in roles ?? [])
        {
            await app.AssignWithoutLocalUserAsync(tenant, user, role);
        }

        return user;
    }

    public static IReadOnlyList<string?> Emails(JsonElement list) =>
        [.. list.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("email").GetString())];

    public static IReadOnlyList<string?> Roles(JsonElement person) =>
        [.. person.GetProperty("roles").EnumerateArray().Select(role => role.GetString())];

    public static string? NextCursor(JsonElement list) => list.GetProperty("nextCursor").GetString();
}
