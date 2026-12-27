using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading.Channels;

using Microsoft.Extensions.Logging;

using TradingEngine.Contracts.OrderEntry;
using TradingEngine.Server.Configuration;

namespace TradingEngine.Server.OrderEntry;

internal sealed class ClientSession(
    TcpClient client,
    ILogger<ClientSession> logger,
    ChannelWriter<QueuedRequest> writer,
    TraderDirectory traders,
    OrderEntryOptions options,
    IReadOnlyList<InstrumentDefinition> instruments,
    ConcurrentDictionary<string, SessionOutbox> outboxes)
{
    private readonly SessionOutbox _outbox = new(options.OutboundCapacity);
    private string? _registeredTrader;
    public async ValueTask RunAsync(CancellationToken cancellationToken)
    {
        using var connection = client;
        EndPoint? endpoint = null;

        try
        {
            endpoint = connection.Client.RemoteEndPoint;
            logger.LogInformation("Session {SessionId} connected from {Endpoint}.", _outbox.SessionId, endpoint);

            var stream = connection.GetStream();
            var traderId = await LogonAsync(stream, cancellationToken);

            if (traderId is null)
                return;

            await RunConnectedAsync(stream, traderId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug("Cancelled session for {Endpoint}.", endpoint);
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException
            or NotSupportedException or EndOfStreamException)
        {
            logger.LogWarning("Invalid order entry frame from {Endpoint} ({ErrorType})",
                endpoint,
                ex.GetType().Name);
        }
        catch (Exception ex) when (ex is IOException or SocketException)
        {
            logger.LogWarning(ex, "Connection to {Endpoint} failed.", endpoint);
        }
        finally
        {
            if (_registeredTrader is not null)
                outboxes.TryRemove(_registeredTrader, out _);

            logger.LogInformation("Session {SessionId} disconnected.", _outbox.SessionId);
        }
    }

    private async Task RunConnectedAsync(
        NetworkStream stream, string traderId, CancellationToken cancellationToken)
    {
        using var session = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        var sending = _outbox.WriteToAsync(stream, session.Token);
        var receiving = ReceiveAsync(stream, traderId, session.Token);

        var finished = await Task.WhenAny(sending, receiving, _outbox.Overflow);
        session.Cancel();

        if (finished == _outbox.Overflow)
            logger.LogWarning("Outbound queue full for session {SessionId}.", _outbox.SessionId);

        try
        {
            await Task.WhenAll(sending, receiving);
        }
        catch (OperationCanceledException) when (session.IsCancellationRequested)
        {
            logger.LogDebug("Session {SessionId} stopped.", _outbox.SessionId);
        }
    }

    private async Task ReceiveAsync(
        NetworkStream stream, string traderId, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var request = await OrderEntryProtocol.ReadRequestAsync(stream, cancellationToken);

            if (request is null)
                return;

            var item = new QueuedRequest(_outbox.SessionId, traderId, request);
            await writer.WriteAsync(item, cancellationToken);
        }
    }

    private async Task<string?> LogonAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.LogonTimeout);

        try
        {
            var request = await OrderEntryProtocol.ReadLogonAsync(stream, timeout.Token);

            if (request is null)
                return null;

            var traderId = traders.Authenticate(request.Token);

            if (traderId is not null && outboxes.TryAdd(traderId, _outbox))
                _registeredTrader = traderId;

            var response = new LogonResponse(
                _registeredTrader, _registeredTrader is null ? [] : instruments);

            await OrderEntryProtocol.WriteLogonResponseAsync(stream, response, timeout.Token);

            return _registeredTrader;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeout.IsCancellationRequested)
        {
            logger.LogWarning("Logon timed out for session {SessionId}.", _outbox.SessionId);
            return null;
        }
    }
}