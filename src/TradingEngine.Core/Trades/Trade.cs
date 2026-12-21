using TradingEngine.Core.Orders;

namespace TradingEngine.Core.Trades;

public sealed record Trade(
    long TradeId,
    long RequestId,
    DateTimeOffset Timestamp,
    OrderKey RestingOrder,
    OrderKey IncomingOrder,
    Side IncomingSide,
    long PriceTicks,
    int Quantity);