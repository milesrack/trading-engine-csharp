namespace TradingEngine.Server.Logging;

internal sealed record LogEntry(
    DateTimeOffset Timestamp,
    string Level,
    string Category,
    int EventId,
    string Message,
    string? Exception
);