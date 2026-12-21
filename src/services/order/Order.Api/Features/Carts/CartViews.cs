namespace Order.Api.Features.Carts;

public sealed record CartView(string? Currency, IReadOnlyList<CartLineView> Lines, int Units, decimal Total, CartActions Actions);

public sealed record CartLineView(Guid ProductId, string Sku, string Name, decimal UnitPrice, int Quantity, decimal LineTotal, bool Available);

public sealed record CartActions(bool CanPlaceOrder);
