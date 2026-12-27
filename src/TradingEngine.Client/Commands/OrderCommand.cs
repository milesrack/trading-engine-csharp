using TradingEngine.Contracts.OrderEntry;

namespace TradingEngine.Client.Commands;

internal abstract record OrderCommand(string Symbol);

internal sealed record SubmitCommand(
    string Symbol, OrderSide Side, int Quantity, decimal LimitPrice, bool PostOnly)
    : OrderCommand(Symbol);

internal sealed record ModifyCommand(
    string Symbol, long OrderId, decimal LimitPrice, int NewRemainingQuantity, bool PostOnly)
    : OrderCommand(Symbol);

internal sealed record CancelCommand(string Symbol, long OrderId)
    : OrderCommand(Symbol);