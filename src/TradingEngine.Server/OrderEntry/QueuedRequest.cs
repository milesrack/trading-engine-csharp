using TradingEngine.Contracts.OrderEntry;

namespace TradingEngine.Server.OrderEntry;

internal readonly record struct QueuedRequest(Guid SessionId, OrderRequest Request);