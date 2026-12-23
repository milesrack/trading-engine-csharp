using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading.Channels;

using Microsoft.Extensions.Logging;

using TradingEngine.Contracts.OrderEntry;

namespace TradingEngine.Server.OrderEntry;

internal sealed class ClientSession(
    TcpClient client,
    ILogger<ClientSession> logger,
    ChannelWriter<QueuedRequest> writer,
    TraderDirectory traders,
    TimeSpan logonTimeout)
{
    private readonly Guid _sessionId = Guid.NewGuid();
    public async ValueTask RunAsync(CancellationToken cancellationToken)
    {
        using var connection = client;
        EndPoint? endpoint = null;

        try
        {
            endpoint = connection.Client.RemoteEndPoint;
            logger.LogInformation("Session {SessionId} connected from {Endpoint}.", _sessionId, endpoint);

            var stream = connection.GetStream();
            var traderId = await LogonAsync(stream, cancellationToken);

            if (traderId is null)
                return;

            while (!cancellationToken.IsCancellationRequested)
            {
                var request = await OrderEntryProtocol.ReadRequestAsync(stream, cancellationToken);

                if (request is null)
                    break;

                var item = new QueuedRequest(_sessionId, traderId, request);
                await writer.WriteAsync(item, cancellationToken);

                var response = await item.Response.WaitAsync(cancellationToken);
                await OrderEntryProtocol.WriteMessageAsync(stream, response, cancellationToken);
            }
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
            logger.LogInformation("Session {SessionId} disconnected.", _sessionId);
        }
    }

    private async Task<string?> LogonAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(logonTimeout);

        try
        {
            var request = await OrderEntryProtocol.ReadLogonAsync(stream, timeout.Token);

            if (request is null)
                return null;

            var traderId = traders.Authenticate(request.Token);

            await OrderEntryProtocol.WriteLogonResponseAsync(
                stream, new LogonResponse(traderId), timeout.Token);

            return traderId;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeout.IsCancellationRequested)
        {
            logger.LogWarning("Logon timed out for session {SessionId}.", _sessionId);
            return null;
        }
    }
}