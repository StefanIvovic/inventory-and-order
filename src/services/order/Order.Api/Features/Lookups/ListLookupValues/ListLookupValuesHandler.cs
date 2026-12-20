using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Lookups;
using Order.Api.Persistence;

namespace Order.Api.Features.Lookups.ListLookupValues;

public sealed class ListLookupValuesHandler(IRequestContext context, OrderDbContext db) : CommandHandler<OrderDbContext>(context, db)
{
    public Task<LookupValuePage> Handle(ListLookupValues query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return Db.ReadValuesAsync(
            new LookupValueQuery(query.TypeCode, query.Q, query.Ids, query.Codes, query.Size, query.After),
            cancellationToken);
    }
}
