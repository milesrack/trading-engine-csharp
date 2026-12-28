using TradingEngine.Contracts.OrderEntry;

namespace TradingEngine.Client;

internal sealed record OrderSnapshot(
    int InstrumentId,
    long OrderId,
    OrderSide Side,
    long PriceTicks,
    long Filled,
    int Remaining,
    int Cancelled);

internal sealed class SessionHistory
{
    private readonly Lock _gate = new();
    private readonly Dictionary<(int InstrumentId, long OrderId), OrderSnapshot> _orders = [];
    private readonly List<ExecutionMessage> _trades = [];

    public OrderSnapshot[] GetOrders()
    {
        lock (_gate)
            return [.. _orders.Values];
    }

    public ExecutionMessage[] GetTrades()
    {
        lock (_gate)
            return [.. _trades];
    }

    public void Record(ServerMessage message)
    {
        lock (_gate)
        {
            switch (message)
            {
                case OrderAcceptedMessage a:
                    var order = new OrderSnapshot(
                        a.InstrumentId, a.OrderId, a.Side, a.PriceTicks, 0, a.InitialQuantity, 0);

                    if (!_orders.TryAdd((a.InstrumentId, a.OrderId), order))
                        throw new InvalidDataException("Duplicate order acknowledgement.");

                    break;

                case OrderModifiedMessage m:
                    var target = (m.InstrumentId, m.OrderId);

                    if (_orders.TryGetValue(target, out var current))
                    {
                        if (current.Remaining == 0 || m.NewRemainingQuantity <= 0)
                            throw new InvalidDataException("Invalid order modification.");

                        _orders[target] = current with
                        {
                            PriceTicks = m.PriceTicks,
                            Remaining = m.NewRemainingQuantity
                        };
                    }

                    break;

                case OrderCancelledMessage c:
                    Reduce(c.InstrumentId, c.OrderId, c.CancelledQuantity, cancelled: true);
                    break;

                case ExecutionMessage e:
                    Reduce(e.InstrumentId, e.OrderId, e.Quantity, cancelled: false);
                    _trades.Add(e);
                    break;
            }
        }
    }

    private void Reduce(int instrumentId, long orderId, int quantity, bool cancelled)
    {
        var key = (instrumentId, orderId);

        if (!_orders.TryGetValue(key, out var order))
            return;

        if (quantity <= 0 || quantity > order.Remaining || (cancelled && quantity != order.Remaining))
            throw new InvalidDataException("Invalid reduction in remaining quantity.");

        _orders[key] = cancelled
            ? order with { Remaining = 0, Cancelled = quantity }
            : order with { Remaining = order.Remaining - quantity, Filled = checked(order.Filled + quantity) };
    }
}