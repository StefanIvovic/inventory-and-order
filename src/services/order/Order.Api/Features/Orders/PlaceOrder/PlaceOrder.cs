namespace Order.Api.Features.Orders.PlaceOrder;

public sealed record PlaceOrder(string? IdempotencyKey);

public sealed record OrderPlacement(OrderView Order, bool Repeated);
