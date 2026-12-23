using TradingEngine.Core.Instruments;
using TradingEngine.Core.Orders;
using TradingEngine.Core.Trades;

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

    private long _lastOrderId;
    private long _lastTradeId;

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

    public OrderResponse SubmitPostOnly(RequestContext context, NewOrder request) =>
        Submit(context, request, postOnly: true).Response;

    public (OrderResponse Response, IReadOnlyList<Trade> Trades) SubmitLimit(
        RequestContext context, NewOrder request) =>
        Submit(context, request, postOnly: false);

    private (OrderResponse Response, IReadOnlyList<Trade> Trades) Submit(
        RequestContext context, NewOrder request, bool postOnly)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        if (request.InstrumentId != Instrument.Id)
            return (context.Reject(RejectionReason.InstrumentNotFound), []);

        if (request.Side is not (Side.Buy or Side.Sell))
            return (context.Reject(RejectionReason.InvalidSide), []);

        if (!Instrument.IsValidQuantity(request.Quantity))
            return (context.Reject(RejectionReason.InvalidQuantity), []);

        if (!Instrument.TryGetPriceTicks(request.LimitPrice, out var priceTicks))
            return (context.Reject(RejectionReason.InvalidPrice), []);

        if (postOnly && GetMatchableLevel(request.Side, priceTicks) is not null)
            return (context.Reject(RejectionReason.WouldTrade), []);

        var order = new Order(
            Instrument,
            checked(++_lastOrderId),
            context.TraderId,
            request.Side,
            priceTicks,
            request.Quantity);

        var trades = MatchAndRest(context, order, postOnly);

        var response = new OrderAccepted(
            context.RequestId,
            context.Timestamp,
            order.Key,
            order.Side,
            order.PriceTicks,
            order.InitialQuantity);

        return (response, trades);
    }

    public OrderResponse ModifyPostOnly(RequestContext context, ModifyOrder request) =>
        Modify(context, request, postOnly: true).Response;

    public (OrderResponse Response, IReadOnlyList<Trade> Trades) ModifyLimit(
        RequestContext context, ModifyOrder request) =>
        Modify(context, request, postOnly: false);

    private (OrderResponse Response, IReadOnlyList<Trade> Trades) Modify(
        RequestContext context, ModifyOrder request, bool postOnly)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        if (request.Target.InstrumentId != Instrument.Id)
            return (context.Reject(RejectionReason.InstrumentNotFound), []);

        if (FindOwnedOrder(request.Target.OrderId, context.TraderId)
            is not OrderLocation location)
        {
            return (context.Reject(RejectionReason.OrderNotFound), []);
        }

        int quantity = request.NewRemainingQuantity;

        if (!Instrument.IsValidQuantity(quantity))
            return (context.Reject(RejectionReason.InvalidQuantity), []);

        if (!Instrument.TryGetPriceTicks(request.LimitPrice, out var priceTicks))
            return (context.Reject(RejectionReason.InvalidPrice), []);

        var order = location.Node.Value;

        if (priceTicks == order.PriceTicks && quantity == order.RemainingQuantity)
            return (context.Reject(RejectionReason.NoChanges), []);

        if (postOnly && GetMatchableLevel(order.Side, priceTicks) is not null)
            return (context.Reject(RejectionReason.WouldTrade), []);

        var response = new OrderModified(
            context.RequestId,
            context.Timestamp,
            order.Key,
            priceTicks,
            quantity);

        if (priceTicks == order.PriceTicks)
        {
            location.Level.ChangeQuantity(location.Node, quantity);
            return (response, []);
        }

        Remove(location);
        order.Modify(priceTicks, quantity);

        var trades = MatchAndRest(context, order, postOnly);
        return (response, trades);
    }

    public OrderResponse Cancel(RequestContext context, CancelOrder request)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        if (request.Target.InstrumentId != Instrument.Id)
            return context.Reject(RejectionReason.InstrumentNotFound);

        if (FindOwnedOrder(request.Target.OrderId, context.TraderId)
            is not OrderLocation location)
        {
            return context.Reject(RejectionReason.OrderNotFound);
        }

        var order = location.Node.Value;
        Remove(location);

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

    private PriceLevel? GetMatchableLevel(Side side, long priceTicks)
    {
        var opposite = side == Side.Buy ? _asks : _bids;

        if (opposite.Count == 0)
            return null;

        var best = opposite.First().Value;

        bool crosses = side == Side.Buy
            ? priceTicks >= best.PriceTicks
            : priceTicks <= best.PriceTicks;

        return crosses ? best : null;
    }

    private IReadOnlyList<Trade> MatchAndRest(
        RequestContext context, Order order, bool postOnly)
    {
        IReadOnlyList<Trade> trades = postOnly ? [] : Match(context, order);

        if (!order.IsFilled)
            AddResting(order);

        return trades;
    }

    private IReadOnlyList<Trade> Match(RequestContext context, Order incoming)
    {
        List<Trade>? trades = null;

        while (!incoming.IsFilled &&
            GetMatchableLevel(incoming.Side, incoming.PriceTicks) is { } level)
        {
            while (!incoming.IsFilled && level.First is { } node)
            {
                var resting = node.Value;

                int quantity = Math.Min(
                    incoming.RemainingQuantity,
                    resting.RemainingQuantity);

                var trade = new Trade(
                    checked(++_lastTradeId),
                    context.RequestId,
                    context.Timestamp,
                    new TradeParticipant(resting.Key, resting.Owner),
                    new TradeParticipant(incoming.Key, incoming.Owner),
                    incoming.Side,
                    level.PriceTicks,
                    quantity);

                ApplyFill(resting.Key.OrderId, quantity);
                incoming.ApplyFill(quantity);

                trades ??= [];
                trades.Add(trade);
            }
        }

        return trades is null ? [] : trades.AsReadOnly();
    }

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

    private OrderLocation? FindOwnedOrder(long orderId, string traderId)
    {
        if (_orders.TryGetValue(orderId, out var location) &&
            location.Node.Value.Owner == traderId)
        {
            return location;
        }

        return null;
    }

    private void Remove(OrderLocation location)
    {
        location.Level.Remove(location.Node);
        RemoveFromIndex(location.Node.Value.Key.OrderId, location.Level);
    }

    private void RemoveFromIndex(long orderId, PriceLevel level)
    {
        _orders.Remove(orderId);

        if (level.IsEmpty)
            GetLevels(level.Side).Remove(level.PriceTicks);
    }
}