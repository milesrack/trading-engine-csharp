using TradingEngine.Core.Instruments;
using TradingEngine.Core.Orders;

namespace TradingEngine.Core.OrderBooks;

public sealed class OrderBook
{
    private readonly record struct OrderLocation(
        PriceLevel Level,
        LinkedListNode<Order> Node);

    private static readonly IComparer<long> DescendingPrice =
        Comparer<long>.Create((left, right) => right.CompareTo(left));

    private readonly SortedDictionary<long, PriceLevel> _bids = [with(DescendingPrice)];
    private readonly SortedDictionary<long, PriceLevel> _asks = [];
    private readonly Dictionary<long, OrderLocation> _orders = [];

    private long _lastOrderId;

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

    public OrderResponse SubmitPostOnly(RequestContext context, NewOrder request)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        if (request.InstrumentId != Instrument.Id)
            return context.Reject(RejectionReason.InstrumentNotFound);

        if (request.Side is not (Side.Buy or Side.Sell))
            return context.Reject(RejectionReason.InvalidSide);

        if (!Instrument.IsValidQuantity(request.Quantity))
            return context.Reject(RejectionReason.InvalidQuantity);

        if (!Instrument.TryGetPriceTicks(request.LimitPrice, out var priceTicks))
            return context.Reject(RejectionReason.InvalidPrice);

        if (WouldTrade(request.Side, priceTicks))
            return context.Reject(RejectionReason.WouldTrade);

        var order = new Order(
            Instrument,
            checked(++_lastOrderId),
            context.TraderId,
            request.Side,
            priceTicks,
            request.Quantity);

        AddResting(order);

        return new OrderAccepted(
            context.RequestId,
            context.Timestamp,
            order.Key,
            order.Side,
            order.PriceTicks,
            order.InitialQuantity);
    }

    public OrderResponse Cancel(RequestContext context, CancelOrder request)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        if (request.Target.InstrumentId != Instrument.Id)
            return context.Reject(RejectionReason.InstrumentNotFound);

        var order = FindOrder(request.Target.OrderId);

        if (order is null || order.Owner != context.TraderId)
            return context.Reject(RejectionReason.OrderNotFound);

        Remove(order.Key.OrderId);

        return new OrderCancelled(
            context.RequestId,
            context.Timestamp,
            order.Key,
            order.RemainingQuantity);
    }

    internal Order? FindOrder(long orderId) =>
        _orders.TryGetValue(orderId, out var location) ? location.Node.Value : null;

    internal void ApplyFill(long orderId, int quantity)
    {
        var location = _orders[orderId];
        location.Level.ApplyFill(location.Node, quantity);

        if (location.Node.Value.IsFilled)
            RemoveFromIndex(orderId, location.Level);
    }

    private SortedDictionary<long, PriceLevel> GetLevels(Side side) =>
    side switch
    {
        Side.Buy => _bids,
        Side.Sell => _asks,
        _ => throw new ArgumentOutOfRangeException(nameof(side))
    };

    private bool WouldTrade(Side side, long priceTicks) =>
    side == Side.Buy
        ? priceTicks >= BestAskTicks
        : priceTicks <= BestBidTicks;

    private void AddResting(Order order)
    {
        var levels = GetLevels(order.Side);

        if (!levels.TryGetValue(order.PriceTicks, out var level))
        {
            level = new PriceLevel(Instrument.Id, order.Side, order.PriceTicks);
            levels.Add(order.PriceTicks, level);
        }

        var node = level.Add(order);
        _orders.Add(order.Key.OrderId, new OrderLocation(level, node));
    }

    private void Remove(long orderId)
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
}