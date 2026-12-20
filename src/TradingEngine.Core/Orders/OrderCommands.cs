namespace TradingEngine.Core.Orders;

public sealed record NewOrder(
    int InstrumentId,
    Side Side,
    decimal LimitPrice,
    int Quantity);

public sealed record ModifyOrder(
    OrderKey Target,
    decimal LimitPrice,
    int NewRemainingQuantity);

public sealed record CancelOrder(OrderKey Target);