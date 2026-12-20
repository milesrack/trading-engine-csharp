namespace TradingEngine.Core.Orders;

public readonly record struct OrderKey(int InstrumentId, long OrderId);