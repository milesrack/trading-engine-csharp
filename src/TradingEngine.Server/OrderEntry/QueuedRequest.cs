using TradingEngine.Contracts.OrderEntry;

namespace TradingEngine.Server.OrderEntry;

internal readonly record struct QueuedRequest(Guid SessionId, string TraderId, OrderRequest Request);