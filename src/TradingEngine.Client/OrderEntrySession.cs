using System.Collections.Concurrent;

using TradingEngine.Contracts.OrderEntry;

namespace TradingEngine.Client;

internal sealed class OrderEntrySession(Stream stream)
{
    private readonly ConcurrentDictionary<long, OrderRequest> _pending = new();
    private long _lastRequestId;
    private TaskCompletionSource? _drained;

    public SessionHistory History { get; } = new();

    public async Task SendAsync(OrderRequest request, CancellationToken cancellationToken)
    {
        var id = request.ClientRequestId;

        if (id <= _lastRequestId)
            throw new ArgumentException("Request IDs must be positive and increasing.", nameof(request));

        _lastRequestId = id;
        _pending[id] = request;

        await OrderEntryProtocol.WriteRequestAsync(stream, request, cancellationToken);
    }

    public async Task ReceiveAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var message = await OrderEntryProtocol.ReadMessageAsync(stream, cancellationToken)
                ?? throw new EndOfStreamException("The server closed the connection.");

            switch (message)
            {
                case OrderResponseMessage response:
                    var request = Match(response);
                    History.Record(response);
                    Console.WriteLine($"{request.GetType().Name} #{request.ClientRequestId} -> {response}");
                    break;

                case ExecutionMessage execution:
                    History.Record(execution);
                    Console.WriteLine(execution);
                    break;

                default:
                    throw new InvalidDataException("Unexpected server message.");
            }

            if (message is OrderResponseMessage completed)
            {
                _pending.TryRemove(completed.ClientRequestId, out _);

                if (Volatile.Read(ref _drained) is { } drained && _pending.IsEmpty)
                    drained.TrySetResult();
            }
        }
    }

    public async Task DrainAsync(TimeSpan timeout, CancellationToken token)
    {
        var drained = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Interlocked.Exchange(ref _drained, drained);

        if (_pending.IsEmpty)
            return;

        try
        {
            await drained.Task.WaitAsync(timeout, token);
        }
        catch (TimeoutException ex)
        {
            throw new TimeoutException("Missing acknowledgements. Some order outcomes are unknown.", ex);
        }
    }

    private OrderRequest Match(OrderResponseMessage response)
    {
        var id = response.ClientRequestId;

        if (!_pending.TryGetValue(id, out var request))
            throw new InvalidDataException($"No pending request for response #{id}.");

        var matches = (request, response) switch
        {
            (_, OrderRejectedMessage) => true,
            (SubmitOrderRequest s, OrderAcceptedMessage a) => s.Side == a.Side && s.Quantity == a.InitialQuantity,
            (ModifyOrderRequest m, OrderModifiedMessage r) => m.OrderId == r.OrderId,
            (CancelOrderRequest c, OrderCancelledMessage r) => c.OrderId == r.OrderId,
            _ => false
        };

        if (!matches || request.InstrumentId != response.InstrumentId)
            throw new InvalidDataException($"Response does not match request #{id}.");

        return request;
    }
}