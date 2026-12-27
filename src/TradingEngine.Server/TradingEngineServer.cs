using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Threading.Channels;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using TradingEngine.Contracts.OrderEntry;
using TradingEngine.Core;
using TradingEngine.Core.Orders;
using TradingEngine.Server.Configuration;
using TradingEngine.Server.OrderEntry;

namespace TradingEngine.Server;

internal sealed class TradingEngineServer : BackgroundService
{
    private readonly ILogger<TradingEngineServer> _logger;
    private readonly OrderEntryOptions _orderEntry;
    private readonly MatchingEngine _engine;
    private readonly ILogger<ClientSession> _sessionLogger;
    private readonly TraderDirectory _traders;
    private readonly IReadOnlyList<InstrumentDefinition> _instruments;
    private readonly ConcurrentDictionary<string, SessionOutbox> _outboxes = new(StringComparer.Ordinal);
    private TcpListener? _listener;

    public TradingEngineServer(
        ILogger<TradingEngineServer> logger,
        IOptions<OrderEntryOptions> orderEntry,
        MatchingEngine engine,
        ILogger<ClientSession> sessionLogger,
        TraderDirectory traders,
        IReadOnlyList<InstrumentDefinition> instruments)
    {
        _logger = logger;
        _orderEntry = orderEntry.Value;
        _engine = engine;
        _sessionLogger = sessionLogger;
        _traders = traders;
        _instruments = instruments;
    }

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        var endpoint = await OrderEntryEndpoint.ResolveAsync(
            _orderEntry.Host, _orderEntry.Port, cancellationToken);

        _listener = new TcpListener(endpoint);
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

        var queue = Channel.CreateBounded<QueuedRequest>(
            new BoundedChannelOptions(_orderEntry.QueueCapacity)
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.Wait
            });

        using var sessions = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var producers = RunSessionsAsync(listener, queue.Writer, sessions.Token);

        try
        {
            var handler = new OrderRequestHandler(_engine);
            long sequence = 0;

            await foreach (var item in queue.Reader.ReadAllAsync())
            {
                sequence = checked(sequence + 1);
                var context = new RequestContext(sequence, item.TraderId, DateTimeOffset.UtcNow);
                var (response, trades) = handler.Handle(context, item.Request);

                if (_outboxes.TryGetValue(item.TraderId, out var origin) && origin.SessionId == item.SessionId)
                    origin.Post(response);

                foreach (var trade in trades)
                {
                    var (resting, incoming) = ExecutionReport.FromTrade(trade);
                    RouteExecution(resting);
                    RouteExecution(incoming);
                }

                _logger.LogInformation(
                    "Processed request {RequestId} from {SessionId} with {ResponseType} and {TradeCount} trades.",
                    context.RequestId,
                    item.SessionId,
                    response.GetType().Name,
                    trades.Count);
            }
        }
        finally
        {
            sessions.Cancel();
            await producers;
        }
    }

    private void RouteExecution(ExecutionReport report)
    {
        if (_outboxes.TryGetValue(report.TraderId, out var outbox))
            outbox.Post(report.Message);
        else
            _logger.LogWarning("No active session for the trade {TradeId} on instrument {InstrumentId}.",
            report.Message.TradeId, report.Message.InstrumentId);

        var message = report.Message;

        _logger.LogDebug(
            "Trade {TradeId} on instrument {InstrumentId} filled {Quantity} units of order {OrderId} at {PriceTicks} ticks.",
            message.TradeId,
            message.InstrumentId,
            message.Quantity,
            message.OrderId,
            message.PriceTicks);
    }

    private async Task RunSessionsAsync(
        TcpListener listener, ChannelWriter<QueuedRequest> writer, CancellationToken stoppingToken)
    {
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
                (client, token) => new ClientSession(
                    client,
                    _sessionLogger,
                    writer,
                    _traders,
                    _orderEntry,
                    _instruments,
                    _outboxes).RunAsync(token));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogDebug("Order entry cancelled during shutdown.");
        }
        finally
        {
            writer.TryComplete();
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
}