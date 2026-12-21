using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using TradingEngine.Server.Configuration;

namespace TradingEngine.Server;

internal sealed class TradingEngineServer : BackgroundService
{
    private readonly ILogger<TradingEngineServer> _logger;
    private readonly OrderEntryOptions _orderEntry;

    public TradingEngineServer(
        ILogger<TradingEngineServer> logger,
        IOptions<OrderEntryOptions> orderEntry)
    {
        _logger = logger;
        _orderEntry = orderEntry.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Trading engine service started. Order entry configured for {Host}:{Port}.",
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