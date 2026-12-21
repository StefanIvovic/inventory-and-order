using BuildingBlocks.Core.Errors;

namespace Order.Api.Ordering;

public sealed class OrderNotCancellableException()
    : DomainException(OrderErrors.OrderNotCancellable, DomainErrorKind.Rule, "Only a confirmed order can be cancelled.");
