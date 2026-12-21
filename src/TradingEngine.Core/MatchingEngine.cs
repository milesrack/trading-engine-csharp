using TradingEngine.Core.Instruments;
using TradingEngine.Core.OrderBooks;
using TradingEngine.Core.Orders;
using TradingEngine.Core.Trades;

namespace TradingEngine.Core;

public sealed class MatchingEngine
{
    private readonly Dictionary<int, OrderBook> _books = [];

    public int InstrumentCount => _books.Count;

    public MatchingEngine(IEnumerable<Instrument> instruments)
    {
        ArgumentNullException.ThrowIfNull(instruments);

        foreach (var instrument in instruments)
        {
            ArgumentNullException.ThrowIfNull(instrument);

            if (!_books.TryAdd(instrument.Id, new OrderBook(instrument)))
            {
                throw new ArgumentException(
                    $"Duplicate instrument ID {instrument.Id}.", nameof(instruments));
            }
        }

        if (_books.Count == 0)
            throw new ArgumentException("At least one instrument is required.", nameof(instruments));
    }

    public OrderResponse SubmitPostOnly(
        RequestContext context, NewOrder request)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        return _books.TryGetValue(request.InstrumentId, out var book)
            ? book.SubmitPostOnly(context, request)
            : context.Reject(RejectionReason.InstrumentNotFound);
    }

    public (OrderResponse Response, IReadOnlyList<Trade> Trades) SubmitLimit(
        RequestContext context, NewOrder request)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        return _books.TryGetValue(request.InstrumentId, out var book)
            ? book.SubmitLimit(context, request)
            : (context.Reject(RejectionReason.InstrumentNotFound), []);
    }

    public OrderResponse ModifyPostOnly(
        RequestContext context, ModifyOrder request)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        return _books.TryGetValue(request.Target.InstrumentId, out var book)
            ? book.ModifyPostOnly(context, request)
            : context.Reject(RejectionReason.InstrumentNotFound);
    }

    public (OrderResponse Response, IReadOnlyList<Trade> Trades) ModifyLimit(
        RequestContext context, ModifyOrder request)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        return _books.TryGetValue(request.Target.InstrumentId, out var book)
            ? book.ModifyLimit(context, request)
            : (context.Reject(RejectionReason.InstrumentNotFound), []);
    }

    public OrderResponse Cancel(
        RequestContext context, CancelOrder request)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        return _books.TryGetValue(request.Target.InstrumentId, out var book)
            ? book.Cancel(context, request)
            : context.Reject(RejectionReason.InstrumentNotFound);
    }
}