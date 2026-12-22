using System.Net;
using System.Net.Sockets;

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
    private TcpListener? _listener;

    public TradingEngineServer(
        ILogger<TradingEngineServer> logger,
        IOptions<OrderEntryOptions> orderEntry,
        MatchingEngine engine)
    {
        _logger = logger;
        _orderEntry = orderEntry.Value;
        _engine = engine;
    }

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        var address = await ResolveAddressAsync(_orderEntry.Host, cancellationToken);

        _listener = new TcpListener(address, _orderEntry.Port);
        _listener.Start();

        _logger.LogInformation(
            "Order entry listening on {Endpoint} with {InstrumentCount} instruments.",
            _listener.LocalEndpoint,
            _engine.InstrumentCount);

        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var listener = _listener
            ?? throw new InvalidOperationException("Order entry listener has not started.");

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                using var client = await listener.AcceptTcpClientAsync(stoppingToken);

                _logger.LogInformation(
                    "Accepted order entry connection from {Endpoint}.",
                    client.Client.RemoteEndPoint);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogDebug("Order entry accept cancelled during shutdown.");
        }
        finally
        {
            listener.Stop();
            _logger.LogInformation("Order entry listener stopped");
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        _listener?.Dispose();
    }

    private static async Task<IPAddress> ResolveAddressAsync(
        string host, CancellationToken cancellationToken)
    {
        if (IPAddress.TryParse(host, out var address))
            return address;

        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            return IPAddress.Loopback;

        var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);

        if (addresses.Length != 1)
            throw new InvalidOperationException(
                $"Order entry host '{host}' must resolve to a single address. Configure an explicit IP address.");

        return addresses[0];
    }
}