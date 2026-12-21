using TradingEngine.Core.Orders;

namespace TradingEngine.Core.OrderBooks;

internal sealed class PriceLevel
{
    private readonly LinkedList<Order> _orders = new();

    public int InstrumentId { get; }
    public Side Side { get; }
    public long PriceTicks { get; }
    public long TotalQuantity { get; private set; }

    public int Count => _orders.Count;
    public bool IsEmpty => Count == 0;
    public LinkedListNode<Order>? First => _orders.First;
    public LinkedListNode<Order>? Last => _orders.Last;

    public PriceLevel(int instrumentId, Side side, long priceTicks)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instrumentId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(priceTicks);

        if (side is not (Side.Buy or Side.Sell))
            throw new ArgumentOutOfRangeException(nameof(side));

        InstrumentId = instrumentId;
        Side = side;
        PriceTicks = priceTicks;
    }

    public LinkedListNode<Order> Add(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);

        if (order.Key.InstrumentId != InstrumentId ||
            order.Side != Side ||
            order.PriceTicks != PriceTicks)
        {
            throw new ArgumentException("Order does not belong at this price level.", nameof(order));
        }

        if (order.IsFilled)
            throw new InvalidOperationException("Cannot add a filled order.");

        var node = _orders.AddLast(order);
        TotalQuantity += order.RemainingQuantity;

        return node;
    }

    public void Remove(LinkedListNode<Order> node)
    {
        _orders.Remove(node);
        TotalQuantity -= node.Value.RemainingQuantity;
    }

    public void ChangeQuantity(LinkedListNode<Order> node, int remainingQuantity)
    {
        EnsureMember(node);

        var order = node.Value;
        int previous = order.RemainingQuantity;

        order.Modify(PriceTicks, remainingQuantity);
        TotalQuantity += remainingQuantity - previous;

        if (remainingQuantity > previous)
        {
            _orders.Remove(node);
            _orders.AddLast(node);
        }
    }

    public void ApplyFill(LinkedListNode<Order> node, int quantity)
    {
        EnsureMember(node);

        var order = node.Value;
        order.ApplyFill(quantity);
        TotalQuantity -= quantity;

        if (order.IsFilled)
            _orders.Remove(node);
    }

    private void EnsureMember(LinkedListNode<Order> node)
    {
        ArgumentNullException.ThrowIfNull(node);

        if (node.List != _orders)
            throw new InvalidOperationException("Order is not on this price level.");
    }
}