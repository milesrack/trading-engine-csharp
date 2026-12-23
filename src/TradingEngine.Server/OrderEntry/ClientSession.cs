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
    ChannelWriter<QueuedRequest> writer)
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

            while (!cancellationToken.IsCancellationRequested)
            {
                var request = await OrderEntryProtocol.ReadRequestAsync(stream, cancellationToken);

                if (request is null)
                    break;

                await writer.WriteAsync(new QueuedRequest(_sessionId, request), cancellationToken);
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
}