using Microsoft.Extensions.Logging;

namespace TradingEngine.Server.Logging;

internal sealed class FileLogger(string category, FileLoggerProvider provider) : ILogger
{
    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel))
            return;

        provider.Enqueue(new LogEntry(
            DateTimeOffset.UtcNow,
            logLevel.ToString(),
            category,
            eventId.Id,
            formatter(state, exception),
            exception?.ToString()));
    }
}