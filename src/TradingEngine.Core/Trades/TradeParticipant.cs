using TradingEngine.Core.Orders;

namespace TradingEngine.Core.Trades;

public readonly record struct TradeParticipant(OrderKey OrderKey, string TraderId);