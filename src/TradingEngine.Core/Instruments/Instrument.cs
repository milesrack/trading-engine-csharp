namespace TradingEngine.Core.Instruments;

public sealed class Instrument
{
    public int Id { get; }
    public string Symbol { get; }
    public decimal TickSize { get; }
    public int LotSize { get; }

    public Instrument(int id, string symbol, decimal tickSize, int lotSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tickSize);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lotSize);

        Id = id;
        Symbol = symbol.Trim().ToUpperInvariant();
        TickSize = tickSize;
        LotSize = lotSize;
    }

    public bool IsValidQuantity(int quantity) =>
        quantity > 0 && quantity % LotSize == 0;

    public bool TryGetPriceTicks(decimal price, out long ticks)
    {
        ticks = 0;

        if (price <= 0 || price % TickSize != 0)
            return false;

        try
        {
            ticks = (long)(price / TickSize);
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }
}