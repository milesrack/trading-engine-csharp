using TradingEngine.Core.Orders;

namespace TradingEngine.Core.Trades;

public sealed record Trade(
    long TradeId,
    long RequestId,
    DateTimeOffset Timestamp,
    TradeParticipant Resting,
    TradeParticipant Incoming,
    Side IncomingSide,
    long PriceTicks,
    int Quantity);