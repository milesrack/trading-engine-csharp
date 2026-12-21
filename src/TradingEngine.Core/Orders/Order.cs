using TradingEngine.Core.Instruments;

namespace TradingEngine.Core.Orders;

public sealed class Order
{
    private readonly Instrument _instrument;

    public OrderKey Key { get; }
    public string Owner { get; }
    public Side Side { get; }
    public long PriceTicks { get; private set; }
    public int InitialQuantity { get; }
    public int RemainingQuantity { get; private set; }
    public long FilledQuantity { get; private set; }

    public bool IsFilled => RemainingQuantity == 0;

    internal Order(
        Instrument instrument,
        long orderId,
        string owner,
        Side side,
        long priceTicks,
        int quantity)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(orderId);
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(priceTicks);

        if (side is not (Side.Buy or Side.Sell))
            throw new ArgumentOutOfRangeException(nameof(side));

        if (!instrument.IsValidQuantity(quantity))
            throw new ArgumentOutOfRangeException(nameof(quantity));

        _instrument = instrument;
        Key = new OrderKey(instrument.Id, orderId);
        Owner = owner;
        Side = side;
        PriceTicks = priceTicks;
        InitialQuantity = quantity;
        RemainingQuantity = quantity;
    }

    internal void Modify(long priceTicks, int remainingQuantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(priceTicks);

        if (!_instrument.IsValidQuantity(remainingQuantity))
            throw new ArgumentOutOfRangeException(nameof(remainingQuantity));

        if (IsFilled)
            throw new InvalidOperationException("Cannot modify a filled order.");

        PriceTicks = priceTicks;
        RemainingQuantity = remainingQuantity;
    }

    internal void ApplyFill(int quantity)
    {
        if (!_instrument.IsValidQuantity(quantity))
            throw new ArgumentOutOfRangeException(nameof(quantity));

        if (quantity > RemainingQuantity)
            throw new InvalidOperationException("Fill exceeds the remaining order quantity.");

        FilledQuantity = checked(FilledQuantity + quantity);
        RemainingQuantity -= quantity;
    }
}