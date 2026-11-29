using Wolverine.Attributes;

namespace Identity.Contracts;

[MessageIdentity("identity.tenant-created.v1")]
public sealed record TenantCreated(string TenantId, Guid AdminUserId);
