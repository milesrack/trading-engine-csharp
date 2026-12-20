using TradingEngine.Core.Instruments;
using TradingEngine.Core.Orders;

namespace TradingEngine.Core.OrderBooks;

internal sealed class OrderBook
{
    private readonly record struct OrderLocation(
        PriceLevel Level,
        LinkedListNode<Order> Node);

    private static readonly IComparer<long> DescendingPrice =
        Comparer<long>.Create((left, right) => right.CompareTo(left));

    private readonly SortedDictionary<long, PriceLevel> _bids = [with(DescendingPrice)];
    private readonly SortedDictionary<long, PriceLevel> _asks = [];
    private readonly Dictionary<long, OrderLocation> _orders = [];

    public Instrument Instrument { get; }
    public int Count => _orders.Count;

    public long? BestBidTicks => _bids.Count == 0 ? null : _bids.First().Key;
    public long? BestAskTicks => _asks.Count == 0 ? null : _asks.First().Key;
    public long? SpreadTicks => BestAskTicks - BestBidTicks;

    public OrderBook(Instrument instrument)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        Instrument = instrument;
    }

    private SortedDictionary<long, PriceLevel> GetLevels(Side side) =>
        side switch
        {
            Side.Buy => _bids,
            Side.Sell => _asks,
            _ => throw new ArgumentOutOfRangeException(nameof(side))
        };

    public Order? FindOrder(long orderId) =>
        _orders.TryGetValue(orderId, out var location) ? location.Node.Value : null;

    public void AddResting(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);

        if (order.Key.InstrumentId != Instrument.Id)
            throw new ArgumentException("Order belongs to another instrument.", nameof(order));

        if (order.IsFilled)
            throw new InvalidOperationException("Cannot rest a filled order.");

        if (_orders.ContainsKey(order.Key.OrderId))
            throw new InvalidOperationException("Order ID is already on the book.");

        if (order.Side == Side.Buy
            ? order.PriceTicks >= BestAskTicks
            : order.PriceTicks <= BestBidTicks)
        {
            throw new InvalidOperationException("A marketable order cannot rest on the book.");
        }

        var levels = GetLevels(order.Side);

        if (!levels.TryGetValue(order.PriceTicks, out var level))
        {
            level = new PriceLevel(Instrument.Id, order.Side, order.PriceTicks);
            levels.Add(order.PriceTicks, level);
        }

        var node = level.Add(order);
        _orders.Add(order.Key.OrderId, new OrderLocation(level, node));
    }

    public void Remove(long orderId)
    {
        var location = _orders[orderId];
        location.Level.Remove(location.Node);
        RemoveFromIndex(orderId, location.Level);
    }

    private void RemoveFromIndex(long orderId, PriceLevel level)
    {
        _orders.Remove(orderId);

        if (level.IsEmpty)
            GetLevels(level.Side).Remove(level.PriceTicks);
    }

    public void ApplyFill(long orderId, int quantity)
    {
        var location = _orders[orderId];
        location.Level.ApplyFill(location.Node, quantity);

        if (location.Node.Value.IsFilled)
            RemoveFromIndex(orderId, location.Level);
    }

}