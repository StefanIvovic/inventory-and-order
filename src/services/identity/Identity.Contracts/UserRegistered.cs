using Wolverine.Attributes;

namespace Identity.Contracts;

[MessageIdentity("identity.user-registered.v1")]
public sealed record UserRegistered(Guid UserId, string TenantId, string UserType, string Email);
