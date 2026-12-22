using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using TradingEngine.Core;
using TradingEngine.Server.Configuration;
using TradingEngine.Server.OrderEntry;

namespace TradingEngine.Server;

internal sealed class TradingEngineServer : BackgroundService
{
    private readonly ILogger<TradingEngineServer> _logger;
    private readonly OrderEntryOptions _orderEntry;
    private readonly MatchingEngine _engine;
    private readonly ILogger<ClientSession> _sessionLogger;
    private TcpListener? _listener;

    public TradingEngineServer(
        ILogger<TradingEngineServer> logger,
        IOptions<OrderEntryOptions> orderEntry,
        MatchingEngine engine,
        ILogger<ClientSession> sessionLogger)
    {
        _logger = logger;
        _orderEntry = orderEntry.Value;
        _engine = engine;
        _sessionLogger = sessionLogger;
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

        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = _orderEntry.MaxSessions,
            CancellationToken = stoppingToken
        };

        try
        {
            await Parallel.ForEachAsync(
                AcceptClientsAsync(listener),
                options,
                (client, token) => new ClientSession(client, _sessionLogger).RunAsync(token));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogDebug("Order entry cancelled during shutdown.");
        }
        finally
        {
            listener.Stop();
            _logger.LogInformation("Order entry listener stopped");
        }
    }

    private static async IAsyncEnumerable<TcpClient> AcceptClientsAsync(
        TcpListener listener,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        while (!cancellationToken.IsCancellationRequested)
            yield return await listener.AcceptTcpClientAsync(cancellationToken);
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