using System.Net;
using System.Net.Sockets;
using System.Text.Json;

using Microsoft.Extensions.Logging;

using TradingEngine.Contracts.OrderEntry;

namespace TradingEngine.Server.OrderEntry;

internal sealed class ClientSession(TcpClient client, ILogger<ClientSession> logger)
{
    public async ValueTask RunAsync(CancellationToken cancellationToken)
    {
        using var connection = client;
        EndPoint? endpoint = null;

        try
        {
            endpoint = connection.Client.RemoteEndPoint;
            logger.LogInformation("Order entry client {Endpoint} connected.", endpoint);

            var stream = connection.GetStream();

            while (!cancellationToken.IsCancellationRequested)
            {
                var request = await OrderEntryProtocol.ReadRequestAsync(stream, cancellationToken);

                if (request is null)
                    break;

                logger.LogInformation(
                    "Received {RequestType} {ClientRequestId} for instrument {InstrumentId} from {Endpoint}",
                    request.GetType().Name,
                    request.ClientRequestId,
                    request.InstrumentId,
                    endpoint);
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
            logger.LogInformation("Order entry client {Endpoint} disconnected.", endpoint);
        }
    }
}