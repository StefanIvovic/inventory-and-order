using BuildingBlocks.Core.Tenancy;

namespace Inventory.Api.Persistence;

public sealed class LocalUser : ITenantOwned
{
    public const string Staff = "staff";
    public const string Customer = "customer";
    public const int UserTypeMaxLength = 32;
    public const int EmailMaxLength = 256;

    public static readonly IReadOnlyList<string> UserTypes = [Staff, Customer];

    private LocalUser()
    {
    }

    public string TenantId { get; private set; } = string.Empty;

    public Guid UserId { get; private set; }

    public string? UserType { get; private set; }

    public string? Email { get; private set; }

    public string? NormalizedEmail { get; private set; }

    public bool IsDisabled { get; private set; }

    public bool IsActiveStaff => UserType == Staff && !IsDisabled;

    public static LocalUser Admin(Guid userId) => new() { UserId = userId, UserType = Staff };

    public static LocalUser Registered(Guid userId, string userType, string email)
    {
        var user = new LocalUser { UserId = userId };
        user.Register(userType, email);
        return user;
    }

    public static LocalUser Disabled(Guid userId) => new() { UserId = userId, IsDisabled = true };

    public void MarkStaff() => UserType ??= Staff;

    public void Register(string userType, string email)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userType);
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        UserType = userType;
        Email = email;
        NormalizedEmail = Normalize(email);
    }

    public static string Normalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.Trim().ToUpperInvariant();
    }

    public void Disable() => IsDisabled = true;
}
