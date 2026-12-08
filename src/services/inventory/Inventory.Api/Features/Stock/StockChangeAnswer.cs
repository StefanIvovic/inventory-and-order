namespace Inventory.Api.Features.Stock;

public sealed record StockChangeAnswer(Guid EntryId, long OnHand);

public sealed record StockChangeOutcome(StockChangeAnswer Answer, bool Repeated);
