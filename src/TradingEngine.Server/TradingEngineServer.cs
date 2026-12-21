using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using TradingEngine.Core;
using TradingEngine.Server.Configuration;

namespace TradingEngine.Server;

internal sealed class TradingEngineServer : BackgroundService
{
    private readonly ILogger<TradingEngineServer> _logger;
    private readonly OrderEntryOptions _orderEntry;
    private readonly MatchingEngine _engine;

    public TradingEngineServer(
        ILogger<TradingEngineServer> logger,
        IOptions<OrderEntryOptions> orderEntry,
        MatchingEngine engine)
    {
        _logger = logger;
        _orderEntry = orderEntry.Value;
        _engine = engine;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Trading engine service started with {InstrumentCount} instruments. Order entry configured for {Host}:{Port}.",
            _engine.InstrumentCount,
            _orderEntry.Host,
            _orderEntry.Port);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("Trading engine service stopped.");
        }
    }
}