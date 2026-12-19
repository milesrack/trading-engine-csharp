using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace TradingEngine.Server;

internal sealed class TradingEngineServer : BackgroundService
{
    private readonly ILogger<TradingEngineServer> _logger;
    public TradingEngineServer(ILogger<TradingEngineServer> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Trading engine service started.");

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