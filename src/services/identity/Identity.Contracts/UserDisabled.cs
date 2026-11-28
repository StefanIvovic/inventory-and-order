using Wolverine.Attributes;

namespace Identity.Contracts;

[MessageIdentity("identity.user-disabled.v1")]
public sealed record UserDisabled(Guid UserId, string TenantId);
