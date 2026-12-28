using System.Net.Sockets;

using Microsoft.Extensions.Options;

using TradingEngine.Client.Commands;
using TradingEngine.Client.Configuration;
using TradingEngine.Contracts.OrderEntry;

namespace TradingEngine.Client;

internal sealed class OrderEntryClient(IOptions<OrderEntryOptions> options)
{
    private readonly OrderEntryOptions _orderEntry = options.Value;

    public async Task RunAsync(string token, CancellationToken cancellationToken)
    {
        using var client = new TcpClient();

        var response = await ConnectAsync(client, token, cancellationToken);
        var traderId = response.TraderId
            ?? throw new UnauthorizedAccessException("Logon rejected.");

        var instruments = IndexInstruments(response.Instruments);
        Console.WriteLine($"Connected to {client.Client.RemoteEndPoint} as {traderId}. Type help for commands.");

        var terminal = new TradingTerminal(instruments.Values);
        var session = new OrderEntrySession(client.GetStream(), terminal.Notify);
        using var connected = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        var receiving = session.ReceiveAsync(connected.Token);
        var sending = SendCommandAsync(session, terminal, instruments, connected.Token);

        await Task.WhenAny(receiving, sending);
        connected.Cancel();

        try
        {
            await Task.WhenAll(receiving, sending);
        }
        catch (OperationCanceledException) when (sending.IsCompletedSuccessfully)
        {
            // The user exited or standard input reached EOF.
        }
    }

    private async Task<LogonResponse> ConnectAsync(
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

            return await OrderEntryProtocol.ReadLogonResponseAsync(stream, timeout.Token)
                ?? throw new EndOfStreamException("The server disconnected during logon.");
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested && timeout.IsCancellationRequested)
        {
            throw new TimeoutException("Connection or logon timed out.", ex);
        }
    }

    private static Dictionary<string, InstrumentDefinition> IndexInstruments(
        IReadOnlyList<InstrumentDefinition> instruments)
    {
        var bySymbol = new Dictionary<string, InstrumentDefinition>(StringComparer.Ordinal);
        var ids = new HashSet<int>();

        if (instruments.Count == 0)
            throw new InvalidDataException("The server returned no instruments.");

        foreach (var i in instruments)
        {
            if (i is null || i.Id <= 0 || i.TickSize <= 0 || i.LotSize <= 0
                || string.IsNullOrWhiteSpace(i.Symbol) || i.Symbol != i.Symbol.Trim().ToUpperInvariant()
                || !ids.Add(i.Id) || !bySymbol.TryAdd(i.Symbol, i))
                throw new InvalidDataException("Invalid or duplicate instrument definition.");
        }

        return bySymbol;
    }

    private async Task SendCommandAsync(
        OrderEntrySession session,
        TradingTerminal terminal,
        IReadOnlyDictionary<string, InstrumentDefinition> instruments,
        CancellationToken cancellationToken)
    {
        long requestId = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var line = await terminal.ReadAsync(cancellationToken);

            switch (line?.Trim().ToLowerInvariant())
            {
                case null:
                case "exit":
                    await session.DrainAsync(_orderEntry.ShutdownTimeout, cancellationToken);
                    return;

                case "help":
                    terminal.Write("""
                        buy|sell SYMBOL QUANTITY PRICE [--post-only]
                        modify SYMBOL ORDER_ID PRICE REMAINING_QUANTITY [--post-only]
                        cancel SYMBOL ORDER_ID
                        instruments
                        orders
                        trades
                        help
                        exit
                        """);
                    continue;

                case "instruments":
                    terminal.Write(string.Join(", ", instruments.Keys.Order()));
                    continue;

                case "orders":
                    terminal.Orders(session.History.GetOrders());
                    continue;

                case "trades":
                    terminal.Trades(session.History.GetTrades());
                    continue;
            }

            var (command, error) = OrderCommandParser.Parse(line);

            if (error is not null)
                terminal.Write(error);

            if (command is null)
                continue;

            if (!instruments.TryGetValue(command.Symbol, out var instrument))
            {
                terminal.Write($"Unknown instrument '{command.Symbol}'.");
                continue;
            }

            var id = checked(++requestId);
            OrderRequest request = command switch
            {
                SubmitCommand s => new SubmitOrderRequest(
                    id, instrument.Id, s.Side, s.LimitPrice, s.Quantity, s.PostOnly),
                ModifyCommand m => new ModifyOrderRequest(
                    id, instrument.Id, m.OrderId, m.LimitPrice, m.NewRemainingQuantity, m.PostOnly),
                CancelCommand c => new CancelOrderRequest(id, instrument.Id, c.OrderId),
                _ => throw new InvalidOperationException("Unknown order command.")
            };

            await session.SendAsync(request, cancellationToken);
        }
    }
}