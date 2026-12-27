using System.Net.Sockets;

using Microsoft.Extensions.Options;

using TradingEngine.Client.Configuration;
using TradingEngine.Contracts.OrderEntry;

namespace TradingEngine.Client;

internal sealed class OrderEntryClient(IOptions<OrderEntryOptions> options)
{
    private readonly OrderEntryOptions _orderEntry = options.Value;

    public async Task RunAsync(string token, CancellationToken cancellationToken)
    {
        using var client = new TcpClient();

        var traderId = await ConnectAsync(client, token, cancellationToken);
        Console.WriteLine($"Connected to {client.Client.RemoteEndPoint} as {traderId}. Press Ctrl+C to disconnect.");

        var session = new OrderEntrySession(client.GetStream());
        await session.ReceiveAsync(cancellationToken);
    }

    private async Task<string> ConnectAsync(
        TcpClient client, string token, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_orderEntry.ConnectionTimeout);

        try
        {
            var endpoint = await OrderEntryEndpoint.ResolveAsync(
                _orderEntry.Host, _orderEntry.Port, timeout.Token);

            await client.ConnectAsync(endpoint, timeout.Token);
            var stream = client.GetStream();

            await OrderEntryProtocol.WriteLogonAsync(
                stream, new LogonRequest(token), timeout.Token);

            var response = await OrderEntryProtocol.ReadLogonResponseAsync(stream, timeout.Token)
                ?? throw new EndOfStreamException("The server disconnected during logon.");

            return response.TraderId
                ?? throw new UnauthorizedAccessException("Logon rejected.");
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested && timeout.IsCancellationRequested)
        {
            throw new TimeoutException("Connection or logon timed out.", ex);
        }
    }
}