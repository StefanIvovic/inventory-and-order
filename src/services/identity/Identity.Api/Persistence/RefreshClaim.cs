namespace Identity.Api.Persistence;

public sealed class RefreshClaim
{
    private RefreshClaim()
    {
    }

    public Guid TokenId { get; private set; }

    public DateTimeOffset ClaimedAt { get; private set; }

    public static RefreshClaim Create(Guid tokenId, DateTimeOffset claimedAt) =>
        new() { TokenId = tokenId, ClaimedAt = claimedAt };
}
