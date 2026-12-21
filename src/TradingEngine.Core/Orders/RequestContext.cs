namespace TradingEngine.Core.Orders;

public sealed class RequestContext
{
    public long RequestId { get; }
    public string TraderId { get; }
    public DateTimeOffset Timestamp { get; }

    public RequestContext(long requestId, string traderId, DateTimeOffset timestamp)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(requestId);
        ArgumentException.ThrowIfNullOrWhiteSpace(traderId);

        RequestId = requestId;
        TraderId = traderId;
        Timestamp = timestamp;
    }

    internal OrderRejected Reject(RejectionReason reason) =>
        new(RequestId, Timestamp, reason);
}