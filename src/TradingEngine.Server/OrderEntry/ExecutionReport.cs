using TradingEngine.Contracts.OrderEntry;
using TradingEngine.Core.Trades;

namespace TradingEngine.Server.OrderEntry;

internal readonly record struct ExecutionReport(string TraderId, ExecutionMessage Message)
{
    public static (ExecutionReport Resting, ExecutionReport Incoming) FromTrade(Trade trade)
    {
        ExecutionReport Create(TradeParticipant participant) =>
            new(participant.TraderId, new ExecutionMessage(
                trade.Timestamp,
                participant.OrderKey.InstrumentId,
                trade.TradeId,
                participant.OrderKey.OrderId,
                trade.PriceTicks,
                trade.Quantity));

        return (Create(trade.Resting), Create(trade.Incoming));
    }
}