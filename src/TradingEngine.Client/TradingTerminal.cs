using System.Globalization;
using System.Text;

using TradingEngine.Contracts.OrderEntry;

namespace TradingEngine.Client;

internal sealed class TradingTerminal(IEnumerable<InstrumentDefinition> instruments)
{
    private readonly Dictionary<int, InstrumentDefinition> _byId = instruments.ToDictionary(i => i.Id);
    private readonly Lock _gate = new();
    private readonly StringBuilder _input = new();
    private bool _reading;

    public async Task<string?> ReadAsync(CancellationToken token)
    {
        if (Console.IsInputRedirected || Console.IsOutputRedirected)
            return await Task.Run(Console.ReadLine, token).WaitAsync(token);

        lock (_gate)
        {
            _input.Clear();
            _reading = true;
            Draw();
        }

        try
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();

                if (!Console.KeyAvailable)
                {
                    await Task.Delay(25, token);
                    continue;
                }

                var key = Console.ReadKey(intercept: true);

                lock (_gate)
                {
                    if (key.Key == ConsoleKey.Enter)
                        return _input.ToString();

                    if (key.KeyChar == '\x04' && _input.Length == 0)
                        return null;

                    if (key.Key == ConsoleKey.Backspace && _input.Length > 0)
                        _input.Length--;
                    else if (key.Key == ConsoleKey.Escape)
                        _input.Clear();
                    else if (key.Key == ConsoleKey.Tab)
                        _input.Append(' ');
                    else if (!char.IsControl(key.KeyChar))
                        _input.Append(key.KeyChar);

                    Draw();
                }
            }
        }
        finally
        {
            lock (_gate)
            {
                _reading = false;
                Console.WriteLine();
            }
        }
    }

    private void Draw()
    {
        var width = Math.Max(1, Console.WindowWidth - 4);
        var start = Math.Max(0, _input.Length - width);
        Console.Write("\r\x1b[2K> " + _input.ToString(start, _input.Length - start));
    }

    public void Write(string text)
    {
        lock (_gate)
        {
            if (_reading)
                Console.Write("\r\x1b[2K");

            Console.WriteLine(text);

            if (_reading)
                Draw();
        }
    }

    private InstrumentDefinition Instrument(int id) =>
        _byId.TryGetValue(id, out var instrument)
            ? instrument
            : throw new InvalidDataException($"Unknown instrument ID {id}.");

    private static string Price(InstrumentDefinition instrument, long ticks) =>
        (instrument.TickSize * ticks).ToString(CultureInfo.InvariantCulture);

    public void Notify(ServerMessage message)
    {
        var i = Instrument(message.InstrumentId);

        var detail = message switch
        {
            OrderAcceptedMessage a =>
                $"#{a.ClientRequestId} accepted order {a.OrderId} {a.Side} {a.InitialQuantity} @ {Price(i, a.PriceTicks)}",
            OrderModifiedMessage m =>
                $"#{m.ClientRequestId} modified order {m.OrderId} to {m.NewRemainingQuantity} @ {Price(i, m.PriceTicks)}",
            OrderCancelledMessage c =>
                $"#{c.ClientRequestId} cancelled {c.CancelledQuantity} on order {c.OrderId}",
            OrderRejectedMessage r =>
                $"#{r.ClientRequestId} rejected {r.Reason}",
            ExecutionMessage e =>
                $"trade {e.TradeId} filled {e.Quantity} @ {Price(i, e.PriceTicks)} on order {e.OrderId}",
            _ => throw new InvalidDataException("Unknown server message.")
        };

        Write($"{i.Symbol}  {detail}");
    }

    public void Orders(OrderSnapshot[] orders)
    {
        var table = new StringBuilder("Symbol    Order Side       Limit   Filled    Open  Cancel");

        foreach (var o in orders)
        {
            var i = Instrument(o.InstrumentId);
            table.AppendLine();
            table.Append($"{i.Symbol,-8} {o.OrderId,6} {o.Side,-4} {Price(i, o.PriceTicks),11} {o.Filled,8} {o.Remaining,7} {o.Cancelled,7}");
        }

        Write(orders.Length == 0 ? "No orders accepted this session." : table.ToString());
    }

    public void Trades(ExecutionMessage[] trades)
    {
        var table = new StringBuilder("UTC       Symbol   Trade  Order       Price     Qty");

        foreach (var t in trades)
        {
            var i = Instrument(t.InstrumentId);
            table.AppendLine();
            table.Append($"{t.Timestamp.UtcDateTime:HH:mm:ss}  {i.Symbol,-8} {t.TradeId,5} {t.OrderId,6} {Price(i, t.PriceTicks),11} {t.Quantity,7}");
        }

        Write(trades.Length == 0 ? "No executions received this session." : table.ToString());
    }
}