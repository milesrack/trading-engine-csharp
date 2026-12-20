namespace TradingEngine.Core.Orders;

public abstract record OrderResponse(long RequestId, DateTimeOffset Timestamp);

public sealed record OrderAccepted(
    long RequestId,
    DateTimeOffset Timestamp,
    OrderKey Key,
    Side Side,
    long PriceTicks,
    int InitialQuantity)
    : OrderResponse(RequestId, Timestamp);

public sealed record OrderModified(
    long RequestId,
    DateTimeOffset Timestamp,
    OrderKey Key,
    long PriceTicks,
    int NewRemainingQuantity)
    : OrderResponse(RequestId, Timestamp);

public sealed record OrderCancelled(
    long RequestId,
    DateTimeOffset Timestamp,
    OrderKey Key,
    int CancelledQuantity)
    : OrderResponse(RequestId, Timestamp);

public sealed record OrderRejected(
    long RequestId,
    DateTimeOffset Timestamp,
    RejectionReason Reason)
    : OrderResponse(RequestId, Timestamp);