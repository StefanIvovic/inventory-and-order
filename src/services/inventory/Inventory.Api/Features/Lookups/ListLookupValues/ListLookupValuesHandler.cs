using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Lookups;
using Inventory.Api.Persistence;

namespace Inventory.Api.Features.Lookups.ListLookupValues;

public sealed class ListLookupValuesHandler(IRequestContext context, InventoryDbContext db) : CommandHandler<InventoryDbContext>(context, db)
{
    public Task<LookupValuePage> Handle(ListLookupValues query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return Db.ReadValuesAsync(
            new LookupValueQuery(query.TypeCode, query.Q, query.Ids, query.Codes, query.Size, query.After),
            cancellationToken);
    }
}
